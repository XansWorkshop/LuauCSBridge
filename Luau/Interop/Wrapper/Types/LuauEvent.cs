using System;
using System.Collections.Generic;
using System.Text;

using Luau.Interop.Attributes;

namespace Luau.Interop.Wrapper.Types {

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
