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

		private const string TCON_METATABLE_STORAGE = "TCON_METATABLE_STORAGE";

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
			@this.PushCFunction(cfunc, (method.DeclaringType?.Name ?? "<?>") + method.Name, 0);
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
		public static T? ReadObject<T>(this LuauState @this, int index) {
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
			@this.GetRef(tag);
			@this.SetMetatable(-2);
			UserdataHandle handle = new UserdataHandle(GCHandle.Alloc(instance));
			Unsafe.WriteUnaligned(userdata, handle);
		}

		#endregion

		/// <summary>
		/// A helper method for the Godot API which pushes a <see cref="Variant"/> into Lua.
		/// <para/>
		/// Not all variant types are supported. Currently, the following types are supported:
		/// <list type="bullet">
		/// <item><see cref="Variant.Type.Nil"/></item>
		/// <item><see cref="Variant.Type.Int"/></item>
		/// <item><see cref="Variant.Type.Float"/></item>
		/// <item><see cref="Variant.Type.String"/></item>
		/// <item><see cref="Variant.Type.StringName"/></item>
		/// <item><see cref="Variant.Type.Bool"/></item>
		/// <item><see cref="Variant.Type.PackedByteArray"/></item>
		/// </list>
		/// </summary>
		/// <param name="this">The state to push the value to.</param>
		/// <param name="value">The value to push.</param>
		/// <exception cref="NotSupportedException">The type of variant is not supported.</exception>
		[Obsolete("Not yet complete!")]
		public static void PushVariant(this LuauState @this, Variant value) {
#warning TODO: The rest of the variant types.

			switch (value.VariantType) {
				case Variant.Type.Nil:
					@this.PushNil();
					return;
				case Variant.Type.Int:
					@this.PushInteger((long)value);
					return;
				case Variant.Type.Float:
					@this.PushNumber((double)value);
					return;
				case Variant.Type.String or Variant.Type.StringName:
					@this.PushString((string)value);
					return;
				case Variant.Type.Bool:
					@this.PushBoolean((bool)value);
					return;
				case Variant.Type.PackedByteArray:
					@this.PushBuffer((byte[])value);
					return;
				default:
					throw new NotSupportedException($"The variant type '{value.VariantType}' is not supported by Lua.");
			}
		}

		#region Table Interaction

		/// <summary>
		/// A utility method that reads from the table at the provided <paramref name="index"/> in the stack, by doing the equivalent
		/// of <c>someTable[<paramref name="key"/>]</c>. The value that is read is pushed onto the stack.
		/// <para/>
		/// Unlike the native methods, you <em>should not</em> push the key onto the stack ahead of time.
		/// </summary>
		/// <param name="this">The state that has the table.</param>
		/// <param name="index">The index of the table to modify on the stack.</param>
		/// <param name="key">The key to set. Must be a Lua-compatible variant type.</param>
		/// <param name="raw">If <see langword="true"/>, the table access is raw (it does not invoke or use <c>__index</c>).</param>
		[Obsolete("Not yet complete!")]
		public static void GetValueInTable(this LuauState @this, int index, Variant key, bool raw) {
			index = @this.ToAbsStackIndex(index);
			if (key.VariantType is Variant.Type.String or Variant.Type.StringName) {
				@this.PushVariant(key);
				if (raw) {
					@this.RawGetField(index, (string)key);
				} else {
					@this.GetField(index, (string)key);
				}
			} else if (raw && key.VariantType is Variant.Type.Int) {
				@this.RawGetI(index, (int)key);
			} else {
				@this.PushVariant(key);
				if (raw) {
					@this.RawGet(index);
				} else {
					@this.GetTable(index);
				}
			}
		}

		/// <summary>
		/// A utility method that modifies the table at the provided <paramref name="index"/> in the stack by doing the equivalent of
		/// <c>someTable[<paramref name="key"/>] = <paramref name="value"/></c>, selecting the most optimized method for the operation.
		/// <para/>
		/// Unlike the native methods, you <em>should not</em> push the key/value onto the stack ahead of time.
		/// </summary>
		/// <param name="state">The state that has the table.</param>
		/// <param name="index">The index of the table to modify on the stack.</param>
		/// <param name="key">The key to set. Must be a Lua-compatible variant type.</param>
		/// <param name="value">The value to set to. Must be a Lua-compatible variant type (see <see cref="LuauState.PushVariant(Variant)"/></param>
		/// <param name="raw">If <see langword="true"/>, the table access is raw (it does not invoke or use <c>__newindex</c>).</param>
		[Obsolete("Not yet complete!")]
		public static void SetValueInTable(this LuauState state, int index, Variant key, Variant value, bool raw = false) {
			index = state.ToAbsStackIndex(index);
			if (key.VariantType is Variant.Type.String or Variant.Type.StringName) {
				state.PushVariant(value);
				if (raw) {
					state.RawSetField(index, (string)key);
				} else {
					state.SetField(index, (string)key);
				}
			} else if (raw && key.VariantType is Variant.Type.Int) {
				state.PushVariant(value);
				state.RawSetI(index, (int)key);
			} else {
				state.PushVariant(key);
				state.PushVariant(value);
				if (raw) {
					state.RawSet(index);
				} else {
					state.SetTable(index);
				}
			}
		}

		#endregion

	}
}
