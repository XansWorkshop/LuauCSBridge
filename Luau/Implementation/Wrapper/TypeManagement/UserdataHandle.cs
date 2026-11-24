using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Reflection.Metadata;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

using Luau.API;
using Luau.Native;

namespace Luau.Implementation.Wrapper.TypeManagement {

	/// <summary>
	/// This struct represents userdata as controlled specifically by C#. In Luau, userdata is just a block of memory.
	/// We need structure to that memory. This provides it.
	/// </summary>
	[StructLayout(LayoutKind.Explicit, Size = 16, Pack = 4)]
	internal unsafe struct UserdataHandle {

		/// <summary>
		/// Indicates what kind of data is stored here.
		/// </summary>
		[FieldOffset(0)]
		internal UserdataType type;

		/// <summary>
		/// The numeric pointer representing this userdata.
		/// </summary>
		[FieldOffset(4)]
		internal ssize_t value;

		/// <summary>
		/// The same as <see cref="value"/> but with its value interpreted as a pointer.
		/// </summary>
		[FieldOffset(4)]
		internal void* valuePtr;

		/// <summary>
		/// The <see cref="RuntimeTypeHandle"/> storing the type of the data stored in this <see cref="UserdataHandle"/>.
		/// </summary>
		[FieldOffset(12)]
		internal ssize_t typeHandle;

		[ThreadStatic, AllowNull]
		private static object?[] INVOKE_ARGS;

		#region Creation

		private UserdataHandle(UserdataType type, ssize_t value, RuntimeTypeHandle typeHandle) {
			this.type = type;
			this.value = value;
			this.typeHandle = typeHandle.Value;
		}

		/*
		/// <summary>
		/// Create a new <see cref="UserdataHandle"/> from a managed reference. This allocates a <see cref="GCHandle"/>
		/// which allows Luau to keep the object alive. Luau's GC will dispose of the <see cref="GCHandle"/> for you, so
		/// there is no need to perform additional management.
		/// <para/>
		/// See also: <see cref="Storing{T}"/> (which should be used whenever possible on structs, and is how you store enums).
		/// <para/>
		/// The object cannot be null. If you wish to store null in Luau, use <see cref="LuauState.PushNil"/>.
		/// </summary>
		/// <typeparam name="T"></typeparam>
		/// <param name="object"></param>
		/// <returns></returns>
		internal static UserdataHandle Referencing<T>(T @object) {
			ArgumentNullException.ThrowIfNull(@object);
			GCHandle gcHandle = GCHandle.Alloc(@object);
			return new UserdataHandle(UserdataType.GCHandle, GCHandle.ToIntPtr(gcHandle), typeof(T).TypeHandle);
		}
		*/

		/// <summary>
		/// Create a new <see cref="UserdataHandle"/> from a managed reference. This allocates a <see cref="GCHandle"/>
		/// which allows Luau to keep the object alive. Luau's GC will dispose of the <see cref="GCHandle"/> for you, so
		/// there is no need to perform additional management.
		/// <para/>
		/// See also: <see cref="Storing{T}"/> (which should be used whenever possible on structs, and is how you store enums).
		/// <para/>
		/// The object cannot be null. If you wish to store null in Luau, use <see cref="LuauState.PushNil"/>.
		/// </summary>
		/// <param name="object"></param>
		/// <returns></returns>
		internal static UserdataHandle Referencing(object @object) {
			ArgumentNullException.ThrowIfNull(@object);
			GCHandle gcHandle = GCHandle.Alloc(@object);
			return new UserdataHandle(UserdataType.GCHandle, GCHandle.ToIntPtr(gcHandle), @object.GetType().TypeHandle);
		}

		/// <summary>
		/// Create a new <see cref="UserdataHandle"/> from a copy of the memory stored in the provided unmanaged struct. 
		/// Since unmanaged structs do not rely on the garbage collector, there is no need to allocate a <see cref="GCHandle"/>.
		/// <para/>
		/// This should be used for both unmanaged structs and for enums.
		/// </summary>
		/// <typeparam name="T"></typeparam>
		/// <param name="value"></param>
		/// <returns></returns>
		internal static UserdataHandle Storing<T>(in T value) {
			if (RuntimeHelpers.IsReferenceOrContainsReferences<T>()) throw new NotSupportedException("To store a value, it must be unmanaged.");
#if DEBUG
			if (typeof(T) == typeof(RuntimeTypeHandle)) throw new InvalidOperationException("Storing a RuntimeTypeHandle is not valid. Store the literal Type reference instead.");
#endif
#pragma warning disable CS8500
			if (sizeof(T) <= sizeof(size_t)) {
				UserdataHandle handle = new UserdataHandle(
					typeof(T).IsEnum ? UserdataType.Enum : UserdataType.TinyUnmanagedMemory,
					0,
					typeof(T).TypeHandle
				);
				void* destination = &handle.value; // Address of the value field itself
				*(T*)destination = value;
				return handle;
			} else {
				if (typeof(T).IsEnum) throw new InvalidOperationException($"Enum is larger than {sizeof(size_t)} bytes??? (if this is less than 8, note that 32 bit is not supported)");
				UserdataHandle handle = new UserdataHandle(
					UserdataType.UnmanagedMemory,
					(ssize_t)NativeMemory.AlignedAlloc((size_t)sizeof(T), (size_t)sizeof(size_t)),
					typeof(T).TypeHandle
				);
				void* destination = handle.valuePtr; // The memory pointed to by the value pointer
				*(T*)destination = value;
				return handle;
			}
#pragma warning restore CS8500
		}

		/// <summary>
		/// The same as <see cref="Storing{T}(in T)"/> but this will unbox <paramref name="value"/> into <paramref name="type"/>.
		/// This method is considerably slower. Try to avoid it.
		/// </summary>
		internal static UserdataHandle StoringUnbox(Type type, object value) {
			INVOKE_ARGS ??= new object[1];
			INVOKE_ARGS[0] = value;
			return (UserdataHandle)STORING.MakeGenericMethod(type).Invoke(null, INVOKE_ARGS)!;
		}

		private static readonly MethodInfo STORING = typeof(UserdataHandle).GetMethod(nameof(Storing), BindingFlags.Public | BindingFlags.Static)!;

		#endregion
	}

	/// <summary>
	/// Used in <see cref="UserdataHandle.type"/>, this indicates how the userdata is stored.
	/// </summary>
	internal enum UserdataType : int {

		/// <summary>
		/// This userdata is not any type in particular.
		/// </summary>
		None,

		/// <summary>
		/// The userdata contains a <see cref="System.Runtime.InteropServices.GCHandle"/>.
		/// This is used to store a C# object.
		/// </summary>
		GCHandle,

		/// <summary>
		/// The userdata contains a pointer to a block of unmanaged memory. 
		/// This is used by unmanaged struct types.
		/// </summary>
		UnmanagedMemory,

		/// <summary>
		/// The userdata represents a block of unmanaged memory smaller than or equal to <see cref="size_t"/> in size. 
		/// It is stored in the <see cref="UserdataHandle.value"/> field itself as a literal, rather than as a pointer.
		/// </summary>
		TinyUnmanagedMemory,

		/// <summary>
		/// The userdata represents an enum value. The <see cref="UserdataHandle.value"/> stores a numeric literal.
		/// </summary>
		Enum

	}
}
