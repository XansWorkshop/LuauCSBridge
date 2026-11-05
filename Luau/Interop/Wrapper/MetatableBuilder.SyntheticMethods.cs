using System;
using System.Collections.Generic;
using System.Text;

using Luau.API;
using Luau.Native;

namespace Luau.Interop.Wrapper {
	partial class MetatableBuilder {

		/// <summary>
		/// Stores the actual code for every synthetic method.
		/// </summary>
		private static unsafe class SyntheticMethods {

			/// <summary>
			/// Luau method, returns the static type table when called on an instance.
			/// </summary>
			/// <param name="L"></param>
			/// <returns></returns>
			internal static int LuauGetType(lua_State L) {
				using LuauState state = new LuauState(L);
				LuauType classValueType = state.GetClassValueType(1);
				if (classValueType == LuauType.Table) {
					return state.Error("Cannot get the class declaration of a class declaration.");
				} else if (classValueType == LuauType.Userdata) {
					int tag = state.GetUserdataTag(1);
					state.PushClassMetatableForType(tag);
					return 1;
				} else if (classValueType == LuauType.LightUserdata) {
					int tag = state.GetLightUserdataTag(1);
					state.PushClassMetatableForType(tag);
					return 1;
				} else {
					return state.Error($"Cannot get the class declaration of {state.RichTypeNameOf(1)}.");
				}
			}

			/// <summary>
			/// The same as C#'s <see langword="is"/> keyword, but this also functions like <see cref="Type.IsAssignableTo(Type?)"/>
			/// if called statically.
			/// </summary>
			/// <param name="L"></param>
			/// <returns></returns>
			internal static int LuauIsA(lua_State L) {
				using LuauState state = new LuauState(L);
				LuauType thisType = state.GetClassValueType(1);
				LuauType otherType = state.GetClassValueType(2);

				int thisTag;
				if (thisType == LuauType.Table) {
					state.GetMetatableField(1, "__typetag");
					thisTag = (int)state.ToInteger(-1);
					state.Pop();
				} else if (thisType == LuauType.Userdata) {
					thisTag = state.GetUserdataTag(1);
				} else if (thisType == LuauType.LightUserdata) {
					thisTag = state.GetLightUserdataTag(1);
				} else {
					return state.Error($"Cannot get the class declaration of {state.RichTypeNameOf(1)}.");
				}

				int otherTag;
				if (otherType == LuauType.Table) {
					state.GetMetatableField(2, "__typetag");
					otherTag = (int)state.ToInteger(-1);
					state.Pop();
				} else if (otherType == LuauType.Userdata) {
					otherTag = state.GetUserdataTag(2);
				} else if (otherType == LuauType.LightUserdata) {
					otherTag = state.GetLightUserdataTag(2);
				} else {
					return state.Error($"Cannot get the class declaration of {state.RichTypeNameOf(1)}.");
				}

				state.PushBoolean(LuauTypeToIDBinding.IsAssignableTo(thisTag, otherTag));
				return 1;
			}

		}

	}
}
