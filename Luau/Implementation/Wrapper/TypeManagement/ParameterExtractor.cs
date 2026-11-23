using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Reflection.Metadata;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

using Godot;

using Luau.API;
using Luau.API.Types;
using Luau.Implementation.Wrapper.TypeManagement;
using Luau.Native;

namespace Luau.Implementation.Wrapper {

	/// <summary>
	/// Used to extract C#-specific parameters out of Luau. This is used in the function adapters, and is not for general usage.
	/// </summary>
	internal static unsafe class ParameterExtractor {

#if false

		/// <summary>
		/// Helper method with a preset message for an invalid type: 
		/// <c>"Invalid type for parameter '<paramref name="parameterName"/>' (expected <paramref name="expected"/>, got <paramref name="got"/>)."</c>
		/// </summary>
		/// <param name="state">The <see cref="LuauState"/> being executed and to throw the error on.</param>
		/// <param name="parameterName">The name of the parameter that the erroneous type was passed into.</param>
		/// <param name="expected">The name of the type of the parameter.</param>
		/// <param name="got">The name of the type that was passed.</param>
		/// <returns></returns>
		private static Exception InvalidType(LuauState state, string parameterName, string expected, string got) {
			throw state.EError($"Invalid type for parameter '{parameterName}' (expected {expected}, got {got}).");
		}

		/// <summary>
		/// Reads a parameter as an object reference. Unmanaged data will not function here unless <typeparamref name="T"/> is a box
		/// for said unmanaged data, like <see cref="Enum"/> or an interface type.
		/// <para/>
		/// This is never <see langword="null"/> unless <paramref name="nullable"/> is <see langword="true"/>.
		/// </summary>
		/// <typeparam name="T"></typeparam>
		/// <param name="state">The <see cref="LuauState"/> being executed and whose stack will be read.</param>
		/// <param name="index">The index of the value to read on the Luau stack.</param>
		/// <param name="nullable">Whether the value being read can be <c>nil</c>, returning <see langword="null"/>.</param>
		/// <param name="parameterName">The name of the parameter being read, for error logging.</param>
		/// <returns></returns>
		internal static T? GetReferenceTypeParameter<T>(LuauState state, int index, bool nullable, string parameterName) where T : class {
			state.EnterLock();
			try {
				
			} finally {
				state.ExitLock();
			}
		}

		/// <summary>
		/// Reads a parameter as a struct. In contrast to <see cref="GetReferenceTypeParameter{T}(LuauState, int, bool, string)"/>, this will unbox
		/// objects into the appropriate struct type when possible.
		/// </summary>
		/// <typeparam name="T"></typeparam>
		/// <param name="state">The <see cref="LuauState"/> being executed and whose stack will be read.</param>
		/// <param name="index">The index of the value to read on the Luau stack.</param>
		/// <param name="parameterName">The name of the parameter being read, for error logging.</param>
		/// <returns></returns>
		internal static T GetValueTypeParameter<T>(LuauState state, int index, string parameterName) where T : struct {
			state.EnterLock();
			try {
				LuauType type = state.TypeOf(index);
				if (type == LuauType.Userdata) {
					int tag = state.GetUserdataTag(index);
					if (tag != LuauTypeStorage.USERDATA_TAG_CSHARP_INSTANCE) {
						throw InvalidType(state, parameterName, typeof(T).Name, "userdata");
					}

					UserdataHandle* udHandle = (UserdataHandle*)state.ToUserdata(index);
					Type? storedType = Type.GetTypeFromHandle(RuntimeTypeHandle.FromIntPtr(udHandle->typeHandle));
					if (storedType == null) throw new InvalidOperationException("Corrupted userdata!");

					if (typeof(T).IsEnum) {
						if (storedType == typeof(Enum)) {
							return (T)GetBoxedEnum(state, parameterName, udHandle, storedType);
						} else if (udHandle->type == UserdataType.Enum) {
#pragma warning disable CS8500 // At this point, we know for a fact that it's an enum value, which is unmanaged.
							return *(T*)&udHandle->value;
#pragma warning restore CS8500
						}

					} else {
						if (udHandle->type is UserdataType.UnmanagedMemory or UserdataType.TinyUnmanagedMemory) {
							void* src;
							if (udHandle->type == UserdataType.TinyUnmanagedMemory) {
								src = &udHandle->value;
							} else {
								src = udHandle->valuePtr;
							}
							if (typeof(T) != storedType) throw new InvalidOperationException("Corrupted userdata!");
							return MemoryMarshal.Read<T>(new ReadOnlySpan<byte>(src, Unsafe.SizeOf<T>()));

						} else if (udHandle->type == UserdataType.GCHandle) {
							object boxed = ResolveGCHandle(state, GCHandle.FromIntPtr(udHandle->value));
							if (boxed is not T result) throw InvalidType(state, parameterName, typeof(T).Name, storedType.Name);
							return result;
						}
					}

					throw InvalidType(state, parameterName, typeof(T).Name, storedType.Name);

				} else {
					throw InvalidType(state, parameterName, typeof(T).Name, state.TypeNameOf(type));
				}
			} finally {
				state.ExitLock();
			}
		}

		#region Helpers

		/// <summary>
		/// A universal handler which reads 
		/// </summary>
		/// <param name="state">The <see cref="LuauState"/> being executed, for error logging.</param>
		/// <param name="parameterName">The name of the parameter this belongs to, for error logging.</param>
		/// <param name="udHandle">The <see cref="UserdataHandle"/> storing the memory.</param>
		/// <param name="storedType">The type that the <see cref="UserdataHandle"/> stores.</param>
		/// <returns></returns>
		private static object BoxStructOrGetReference(LuauState state, string parameterName, UserdataHandle* udHandle, Type storedType) {
			if (udHandle->type == UserdataType.GCHandle) {
				return ResolveGCHandle(state, GCHandle.FromIntPtr(udHandle->value));
			} else if (udHandle->type is UserdataType.UnmanagedMemory or UserdataType.TinyUnmanagedMemory) {
				return GetBoxedStruct(state, parameterName, udHandle, storedType);
			} else if (udHandle->type == UserdataType.Enum) {
				return GetBoxedEnum(state, parameterName, udHandle, storedType);
			}
			throw new InvalidOperationException("Corrupted UserdataHandle encountered (undefined type).");
		}

		/// <summary>
		/// Helper routine used when calling <see cref="GetReferenceTypeParameter{T}(LuauState, int, bool, string)"/> with its
		/// generic type parameter set to <see cref="Enum"/> which handles all valid storage methods where a <see cref="GCHandle"/>
		/// stored a boxed <see cref="Enum"/> already, or where a numeric value was stored.
		/// </summary>
		/// <param name="state">The <see cref="LuauState"/> that was read from, for errors.</param>
		/// <param name="parameterName">The name of the parameter, for errors.</param>
		/// <param name="udHandle">The <see cref="UserdataHandle"/> keeping the memory for the object.</param>
		/// <param name="storedType">The stored object type.</param>
		/// <returns></returns>
		private static object GetBoxedEnum(LuauState state, string parameterName, UserdataHandle* udHandle, Type storedType) {
			if (udHandle->type == UserdataType.GCHandle && storedType == typeof(Enum)) {
				// n.b. the == Enum check up above is a short circuit, since, if the value is an enum value, it CAN'T be in GCHandle mode.
				// GCHandle mode stores managed objects. Enum values are unmanaged. When creating a UserdataHandle with an enum, it does not
				// use GCHandle mode in the first place! The only time GCHandle mode is used is if we pass in a boxed Enum.
				return ResolveGCHandle(state, GCHandle.FromIntPtr(udHandle->value));
				// ^ We can also assume this is Enum because of the check up above.

			} else if (udHandle->type == UserdataType.Enum) {
				// In this case, storedType will be an actual enum's type, not the box literal. We must box it.
				// In contrast with the above condition, UserdataHandle will never set its type to Enum unless it's storing an enum.
				ulong* datablock = (ulong*)&udHandle->value;
				return Enum.ToObject(storedType, *datablock);
			}

			throw InvalidType(state, parameterName, "Enum", storedType.Name);
		}

		/// <summary>
		/// Specifically boxes either <see cref="UserdataType.UnmanagedMemory"/> and <see cref="UserdataType.TinyUnmanagedMemory"/>.
		/// Other types will raise an exception.
		/// </summary>
		/// <param name="state">The <see cref="LuauState"/> that was read from, for errors.</param>
		/// <param name="parameterName">The name of the parameter, for errors.</param>
		/// <param name="udHandle">The <see cref="UserdataHandle"/> keeping the memory for the object.</param>
		/// <param name="storedType">The stored object type.</param>
		/// <returns></returns>
		/// <exception cref="InvalidOperationException"></exception>
		private static object GetBoxedStruct(LuauState state, string parameterName, UserdataHandle* udHandle, Type storedType) {
			object boxed;
			if (udHandle->type == UserdataType.TinyUnmanagedMemory) {
				// The code below will raise an exception if it's not an unmanaged struct since it will violate generic type constraints.
				// That is also an error case indicative of a corrupted UserdataHandle.
				boxed = UnmanagedHacks.Read(storedType, new ReadOnlySpan<byte>(&udHandle->value, sizeof(size_t)));
			} else if (udHandle->type == UserdataType.UnmanagedMemory) {
				// See comments above.
				int size = UnmanagedHacks.SizeOf(storedType);
				boxed = UnmanagedHacks.Read(storedType, new ReadOnlySpan<byte>(udHandle->valuePtr, size));
			} else {
				throw new InvalidOperationException("Unsupported value extraction.");
			}
			return boxed;
		}

		/// <summary>
		/// Helper method that reads the target of a <see cref="GCHandle"/>, or raises an appropriate error if it is not allocated.
		/// </summary>
		/// <param name="state">The <see cref="LuauState"/> being executed, for error logging.</param>
		/// <param name="handle">The <see cref="GCHandle"/> holding the object reference.</param>
		/// <returns></returns>
		private static object ResolveGCHandle(LuauState state, GCHandle handle) {
			// n.b. checking storedType is not necessary. The type of GCHandle.Target is always the same.
			if (!handle.IsAllocated) throw state.EError("GCHandle was not allocated (a possible use-after-free was attempted, or zeroed userdata was stored in Luau).");
			return handle.Target ?? throw state.EError("Illegal GCHandle setup. Null was stored, but this is disallowed. We have nil for a reason.");
		}

		#endregion

#endif
	}
}
