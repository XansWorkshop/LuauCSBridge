using System;
using System.Collections.Generic;
using System.Text;

namespace Luau {

	/// <summary>
	/// An <see cref="Exception"/> type which wraps a <see cref="LuauStatus"/>
	/// </summary>
	public class LuauStatusException : Exception {

		/// <summary>
		/// The status code of this error.
		/// </summary>
		public LuauStatus Status { get; }

		/// <inheritdoc cref="LuauStatusException"/>
		public LuauStatusException(LuauStatus status, string? message) : base(message) {
			Status = status;
		}

	}
}
