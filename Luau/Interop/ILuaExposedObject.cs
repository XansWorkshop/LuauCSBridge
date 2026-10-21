using System;
using System.Collections.Generic;
using System.Text;

using Godot;

namespace Luau.Interop {

	/// <summary>
	/// Represents a C# object which is exposed to Lua.
	/// </summary>
	public interface ILuaExposedObject {

		void RegisterLuaMethodCalls(LuauState state) {

		}

	}
}
