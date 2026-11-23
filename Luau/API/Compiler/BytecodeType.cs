using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;

using Luau.Native;

namespace Luau.API.Compiler {

	/// <summary>
	/// Represents a Luau type as it exists in Luau's bytecode.
	/// <para/>
	/// <strong>Note:</strong> This does not map to <see cref="LuauType"/>. Do not confuse these!
	/// </summary>
	public enum BytecodeType {
		/// <summary>
		/// Represents no value, like <c>null</c> but for both values and references.
		/// </summary>
		Nil = 0,

		/// <summary>
		/// Represents a <see cref="bool"/> value.
		/// </summary>
		Boolean,

		/// <summary>
		/// Represents a <see cref="double"/> value.
		/// </summary>
		Number,

		/// <summary>
		/// Represents a <see cref="string"/> value.
		/// </summary>
		String,

		/// <summary>
		/// Represents a Luau table.
		/// </summary>
		Table,

		/// <summary>
		/// Represents a Luau or C function.
		/// </summary>
		Function,

		/// <summary>
		/// Represents a <see cref="LuauState"/>.
		/// </summary>
		Thread,

		/// <summary>
		/// Represents a Luau userdata.
		/// </summary>
		Userdata,

		/// <summary>
		/// Represents a <see cref="Vector4"/>.
		/// </summary>
		Vector,

		/// <summary>
		/// Represents a <see cref="byte"/>[].
		/// </summary>
		Buffer,

		/// <summary>
		/// Represents a <see cref="long"/>.
		/// </summary>
		Integer,

		/// <summary>
		/// Represents a custom Luau class as declared by C++.
		/// </summary>
		Class,

		/// <summary>
		/// Represents a custom Luau object as declared by C++.
		/// </summary>
		Object,

		/// <summary>
		/// Represents all types.
		/// </summary>
		Any = 15,

		/// <summary>
		/// The starting ordinal for tagged userdata.
		/// </summary>
		TaggedUserdataBase = 64,

		/// <summary>
		/// The last ordinal for tagged userdata, exclusive.
		/// </summary>
		TaggedUserdataEnd = 64 + 32,

		/// <summary>
		/// Can be ORed into a type to indicate that it may be nil.
		/// </summary>
		FlagOptional = 1 << 7,

		/// <summary>
		/// Represents a garbage/invalid type.
		/// </summary>
		Invalid = 256,
	};
}
