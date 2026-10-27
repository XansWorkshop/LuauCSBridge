using System;
using System.Collections.Generic;
using System.Text;

using Luau.Native;

namespace Luau {

	/// <summary>
	/// An <see cref="Exception"/> type which wraps a <see cref="LuauStatus"/>
	/// </summary>
	public class LuauStatusException : Exception {

		/// <summary>
		/// The status code of this error.
		/// </summary>
		public LuauStatus Status { get; }

		/// <summary>
		/// If present, this is the stack trace of the error as Luau sees it. May be <see langword="null"/>.
		/// </summary>
		public string? LuauStackTrace { get; }

		/// <inheritdoc cref="LuauStatusException"/>
		public LuauStatusException(LuauStatus status, string? message, string? trace) : base(message) {
			Status = status;
			LuauStackTrace = trace;
		}

	}
}
