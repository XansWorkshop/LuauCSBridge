#if false
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

using Luau.API;
using Luau.Native;

namespace Luau.Interop.Wrapper {
	unsafe partial class MetatableBuilder {

		/// <summary>
		/// The name of the metatable field used for type definitions. It is intended to be used to check validity of a type declaration
		/// (the empty table created to represent a C# type in tandem with a metatable) and its keys are the type declarations of every known type,
		/// with the exception of <see cref="void"/> (tag ID 0). Its values are true.
		/// </summary>
		public const string METAFIELD_CLASS_DICTIONARY = "typedefs";

		/// <summary>
		/// A contiguous, null-terminated array of UTF-8 encoded strings storing every single
		/// registered type's name. This is used for the C++ injection to __type.
		/// </summary>
		/// <remarks>
		/// This memory is unmanaged.
		/// </remarks>
		private static byte** PTR_NAMES;

		/// <summary>
		/// Populates an internal buffer with the names of every type, and then tells the Luau VM to use
		/// the custom method to acquire names from this array.
		/// </summary>
		internal static void InitializeTypeNamePointers() {
			
			NativeBindings.xan_setTypeMetamethodShim(&GetCustomTypeName);
		}

		/// <summary>
		/// Frees the memory of <see cref="PTR_NAMES"/> and clears <see cref="PTR_NAME_OFFSETS"/>, and tells the Luau VM to no longer fall
		/// back to the custom method to resolve names.
		/// </summary>
		internal static void FreeTypeNamePointers() {
			NativeMemory.AlignedFree(PTR_NAMES);
			PTR_NAMES = null;

			NativeBindings.xan_setTypeMetamethodShim(null);
		}

		/// <summary>
		/// The "monotable" is the workaround for an implementation detail of Lua wherein <c>__eq</c> is not called for types with different metatables.
		/// By representing each type with its own metatable, we omit the possibility for custom <c>__eq</c> implementations based on C# operator
		/// overloads, implementations of <see cref="IEquatable{T}"/>, and/or overrides to <see cref="object.Equals(object?)"/>.
		/// <para/>
		/// The monotable solves this problem by being the one shared metatable for every C# type. Its metamethods all "proxy out" to the correct choice
		/// given the userdata tag
		/// </summary>
		internal static void AssembleMonotable(LuauState state) {

			state.NewTable();
			int metatable = state.GetTop();

			// Custom __type which redirects to the shim set just above, by being set to a boolean value.
			// If Luau: Conservatory Edition is not in use, this does nothing.
			state.PushBoolean(true);
			state.RawSetField(metatable, "__type");

			// The traditional way to hide a metatable:
			state.PushBoolean(false);
			state.RawSetField(metatable, "__metatable");

			// Custom metatable field in Luau: Conservatory Edition. If set, the __metatable field is
			// actually *hidden* hidden (i.e. getmetatable() returns nil, not the false value set above).
			// A custom message is used as an error when setmetatable() is called.
			state.PushBoolean(true);
			state.RawSetField(metatable, "__xan_metatable_hidden");

			
		}

		/// <summary>
		/// This method looks up a field in the Monotable to locate the equivalent "metatable" that would have been assigned
		/// to a class in the original system.
		/// </summary>
		/// <param name="L"></param>
		/// <returns></returns>
		[UnmanagedCallersOnly]
		private static int ResolveInnerMetatable(PLuaState L) {
			using LuauState state = new LuauState(L);
			return 0;
		}

		/// <summary>
		/// This method observes the table or (light)userdata passed as an argument. It returns two values, the first is the
		/// static type table for the provided argument (if a table was passed, it will be that table) <em>if it is a valid reference</em>,
		/// or <c>nil</c> otherwise. The second value is true or false to indicate that the value passed in was static (true if
		/// a table was passed, false if a (light)userdata was passed).
		/// </summary>
		/// <param name="L"></param>
		/// <returns></returns>
		[UnmanagedCallersOnly]
		private static int GetTypeReference(PLuaState L) {
			using LuauState state = new LuauState(L);
			LuauType type = state.TypeOf(1);
			if (type == LuauType.Table) {
				state.CheckStack(3);
				state.RawGetField(LuauState.LUA_REGISTRYINDEX, LuauState.REGISTRY_MONOTABLE);
				state.RawGetField(-1, METAFIELD_CLASS_DICTIONARY);
				state.PushValue(1);
				state.RawGet(-2);
				if (state.IsBoolean(-1) && state.ToBoolean(-1)) {
					state.Pop(3);

					state.PushValue(1);
					state.PushBoolean(true);
					return 2;
				} else {
					state.Pop(3);
				}
			} else if (type == LuauType.Userdata) {
				// Userdata needs to check the type tag
				int tag = state.GetUserdataTag(1);

			} else if (type == LuauType.LightUserdata) {
				// Light userdata just needs a type check.
				state.CheckStack(2);

				int tag = state.GetLightUserdataTag(1);
				int maxTag = LuauTypeToIDBinding.GetTagCount();
				if (tag != 0 && tag < maxTag && LuauTypeToIDBinding.GetTypeByTag(tag).IsEnum) {
					state.PushClassTableForType(tag);
					state.PushBoolean(false);
					return 2;
				}

			}
			state.PushNil();
			state.PushBoolean(false);
			return 2;
		}

		[UnmanagedCallersOnly]
		private static byte* GetCustomTypeName(PLuaState L, int tag) {
			return PTR_NAMES[tag];
		}
	}
}
#endif