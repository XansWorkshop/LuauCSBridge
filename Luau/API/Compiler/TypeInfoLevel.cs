using System;
using System.Collections.Generic;
using System.Text;

namespace Luau.API.Compiler {

	/// <summary>
	/// The manner in which type information should be used to guide the compiler.
	/// This is used to optimize type-annotated Luau code.
	/// </summary>
	public enum TypeInfoLevel {

		/// <summary>
		/// Optimize Luau's native modules only.
		/// </summary>
		NativeModules,

		/// <summary>
		/// Optimize both Luau's native modules, and additional modules provided to the compiler.
		/// </summary>
		AllModules,

	}
}
