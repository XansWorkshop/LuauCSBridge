using System;
using System.Collections.Generic;
using System.Text;

using Luau.Interop.Attributes;

namespace Luau.API.Types {

	/// <summary>
	/// This is a helper type which represents an event in Luau.
	/// <para/>
	/// Its functionality is strongly inspired by Roblox's <c>RobloxScriptSignal</c> type, and it has the same API.
	/// Unlike their type, however, this can be constructed in Luau code.
	/// </summary>
	[ExposeToLuau]
	public sealed class LuauEvent {

		/// <summary>
		/// The name of this event.
		/// </summary>
		[LuauProperty]
		public string Name { get; }

		/// <summary>
		/// Create a new event with a specific name.
		/// </summary>
		/// <param name="name"></param>
		[LuauConstructor]
		public LuauEvent(string name) {
			ArgumentException.ThrowIfNullOrWhiteSpace(name);
			Name = name;
		}

		[LuauMethod]
		public override string ToString() {
			return $"{nameof(LuauEvent)}[{nameof(Name)}={Name}]";
		}

	}
}
