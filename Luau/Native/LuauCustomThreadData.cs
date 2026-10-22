using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Text;

namespace Luau.Native {

	/// <summary>
	/// This data is associated with custom Luau threads. It is stored in the thread data slot via a <see cref="GCHandle"/>.
	/// </summary>
	public sealed class LuauCustomThreadData {

		/// <summary>
		/// The name of this thread.
		/// </summary>
		public string Name { get; set; } = string.Empty;

		/// <summary>
		/// Stores the string being printed.
		/// </summary>
		public StringBuilder PrintBuffer { get; } = new StringBuilder();

	}
}
