using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

using Godot;

using Luau.Delegates;
using Luau.Interop;
using Luau.Interop.Wrapper;
using Luau.Native;

namespace Luau {
	using size_t = nuint;

	/// <summary>
	/// Helper methods for <see cref="LuauState"/>.
	/// </summary>
	public static class LuauStateExtensions {

		#region Methods

		/// <summary>
		/// A smarter variant of <see cref="LuauState.PushCFunction(LuauFunction, string, int)"/> which automatically processes and wraps
		/// an entire C# Delegate. Returns the wrapped function.
		/// <para/>
		/// This method is cached, so if the same delegate reference is passed in, a new C method will not be generated.
		/// </summary>
		/// <param name="method"></param>
		public static LuauFunction PushCSFunction(this LuauState @this, Delegate method) {
			LuauFunction cfunc = MethodCallAdapter.GetLuaCallable(method);
			@this.PushCFunction(cfunc, cfunc.Method.Name, 0);
			return cfunc;
		}


		/// <inheritdoc cref="PushCSFunction(LuauState, Delegate)"/>
		public static LuauFunction PushCSFunction(this LuauState @this, MethodInfo method) {
			LuauFunction cfunc = MethodCallAdapter.GetLuaCallable(method);
			@this.PushCFunction(cfunc, cfunc.Method.Name, 0);
			return cfunc;
		}

		/// <inheritdoc cref="PushCSFunction(LuauState, Delegate)"/>
		public static LuauFunction PushCSFunction(this LuauState @this, ConstructorInfo method) {
			LuauFunction cfunc = MethodCallAdapter.GetLuaCallable(method);
			@this.PushCFunction(cfunc, cfunc.Method.Name, 0);
			return cfunc;
		}

		#endregion

		#region Read Objects

		/// <summary>
		/// Reads an unmanaged struct from a userdata in Luau. If the value is nil, <see langword="default"/> is returned.
		/// </summary>
		/// <typeparam name="T"></typeparam>
		/// <param name="this">The state to read the value from.</param>
		/// <param name="index">The location on the stack to read the value from.</param>
		/// <returns></returns>
		public static T ReadUnmanaged<T>(this LuauState @this, int index) where T : unmanaged {
			int tag = LuauTypeToIDBinding.GetTagByType(typeof(T));
			LuauType type = @this.TypeOf(index);
			if (type != LuauType.Userdata) {
			if (type == LuauType.Nil) {
					return default;
			}
				throw new InvalidOperationException("The type of the value on the stack at the provided index is not userdata.");
			}

			int storedTag = @this.GetUserdataTag(index);
			if (storedTag != tag) {
				throw new InvalidOperationException($"The type tag stored at the provided value ({storedTag}, corresponding to {(LuauTypeToIDBinding.GetTypeByTag_NoExcept(storedTag)?.Name ?? "<no known type>")}) is different than the type tag of {typeof(T)} ({tag})");
			}

			unsafe {
				UserdataHandle* handle = (UserdataHandle*)@this.ToUserdataTagged(index, tag);
				if (handle->type == UserdataType.None) {
					throw new InvalidOperationException("Invalid object reference.");
				} else if (handle->type == UserdataType.UnmanagedMemory) {
					scoped ReadOnlySpan<byte> memory = new ReadOnlySpan<byte>((void*)handle->value, sizeof(T));
					return MemoryMarshal.Read<T>(memory);
				} else if (handle->type == UserdataType.GCHandle) {
					throw new InvalidOperationException("Unexpected mismatch in type (unmanaged memory block was assigned managed GCHandle?)");
				} else {
					throw new InvalidOperationException("Unexpected nonsense type for UserdataHandle");
				}
			}
		}

		/// <summary>
		/// Reads a managed object from a userdata in Luau. If the value is read as nil, this returns <see langword="default"/>.
		/// It is not possible to store a null reference in userdata, so any null reference will be nil instead.
		/// </summary>
		/// <typeparam name="T"></typeparam>
		/// <param name="this">The state to read the value from.</param>
		/// <param name="index">The location on the stack to read the value from.</param>
		/// <returns></returns>
		public static T? ReadManaged<T>(this LuauState @this, int index) {
			int tag = LuauTypeToIDBinding.GetTagByType(typeof(T));
			LuauType type = @this.TypeOf(index);
			if (type != LuauType.Userdata) {
				if (type == LuauType.Nil) {
					return default;
				}
				throw new InvalidOperationException("The type of the value on the stack at the provided index is not userdata.");
			}

			int storedTag = @this.GetUserdataTag(index);
			if (storedTag != tag) {
				throw new InvalidOperationException($"The type tag stored at the provided value ({storedTag}, corresponding to {(LuauTypeToIDBinding.GetTypeByTag_NoExcept(storedTag)?.Name ?? "<no known type>")}) is different than the type tag of {typeof(T)} ({tag})");
			}

			unsafe {
				UserdataHandle* handle = (UserdataHandle*)@this.ToUserdataTagged(index, tag);
				if (handle->type == UserdataType.None) {
					throw new InvalidOperationException("Invalid object reference.");
				} else if (handle->type == UserdataType.UnmanagedMemory) {
					throw new InvalidOperationException("Unexpected mismatch in type (object type was assigned unmanaged memory?)");
				} else if (handle->type == UserdataType.GCHandle) {
					GCHandle gchandle = GCHandle.FromIntPtr(handle->value);
					if (gchandle.IsAllocated) {
						if (gchandle.Target is not T properInstance) {
							throw new InvalidOperationException($"Unexpected class mismatch? {gchandle.Target!.GetType()} was stored but {typeof(T)} was extracted.");
						}
						return properInstance;
					} else {
						throw new InvalidOperationException("A GCHandle was not allocated?");
					}
				} else {
					throw new InvalidOperationException("Unexpected nonsense type for UserdataHandle");
				}
			}
		}

		#endregion

		#region Push Objects

		/// <summary>
		/// Push an unmanaged struct to the Luau stack. Luau is given a copy of the memory of the struct, so modifications
		/// made in Lua or in C# will not be shared.
		/// </summary>
		/// <typeparam name="T"></typeparam>
		/// <param name="this">The <see cref="LuauState"/> to push to.</param>
		/// <param name="structure">The structure to push.</param>
		public static unsafe void PushUnmanaged<T>(this LuauState @this, in T structure) where T : unmanaged {
			int tag = LuauTypeToIDBinding.GetTagByType(typeof(T));
			void* userdata = @this.NewUserdataTagged(sizeof(UserdataHandle), tag);
			void* structureCopy = NativeMemory.AlignedAlloc((size_t)sizeof(T), 4);
			UserdataHandle handle = new UserdataHandle(structureCopy);
			Unsafe.Write(structureCopy, structure);
			Unsafe.WriteUnaligned(userdata, handle);
		}

		/// <summary>
		/// Push a managed object or struct to the stack.
		/// </summary>
		/// <typeparam name="T"></typeparam>
		/// <param name="this">The <see cref="LuauState"/> to push to.</param>
		/// <param name="instance">The instance of an object to push.</param>
		public static unsafe void PushManaged<T>(this LuauState @this, T instance) {
			int tag = LuauTypeToIDBinding.GetTagByType(typeof(T));
			void* userdata = @this.NewUserdataTagged(sizeof(UserdataHandle), tag);

			// Now we need to grab the metatable from the registry.
			_ = @this.RawGetField(LuauState.LUA_REGISTRYINDEX, LuauState.REGISTRY_TYPE_CACHE_NAME);
			_ = @this.RawGetI(-1, tag);
			@this.Replace(-2); 
			// ^ The stack before this is (registry thing, metatable) and I just want it to be (metatable), so we replace the registry thing with this.
			// Replace pops the top off of the stack, but that's fine, it's still the metatable here now because I replaced registry thing with metatable.
			@this.SetMetatable(-2);

			// Now the userdata is the last thing on the stack. Cool and good.
			UserdataHandle handle = new UserdataHandle(GCHandle.Alloc(instance));
			Unsafe.WriteUnaligned(userdata, handle);
		}

		#endregion

	}
}
