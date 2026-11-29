using System;
using System.Collections.Generic;
using System.Text;

using Luau.Native;

namespace Luau.API {

	/// <summary>
	/// An <see cref="Exception"/> type which wraps around a <see cref="LuauStatus"/>, error message, and traceback.
	/// <para/>
	/// Most methods that return <see cref="LuauStatus"/> will raise this exception in the event of failure.
	/// </summary>
	public class LuauStatusException : Exception {

		/// <summary>
		/// The status code of this error.
		/// </summary>
		public LuauStatus Status { get; }

		/// <summary>
		/// The actual message from Luau itself, if it provided one.
		/// </summary>
		public string? LuauMessage { get; }

		/// <summary>
		/// If present, this is the stack trace of the error as Luau sees it. May be <see langword="null"/>.
		/// </summary>
		public string? LuauStackTrace { get; }

		/// <summary>
		/// Helper method to assemble the exception's message.
		/// </summary>
		/// <param name="luauMsg">The message sent by Luau, if it sent one.</param>
		/// <param name="luauTrace">The debug trace sent by Luau, if it sent one.</param>
		/// <param name="newLuauMsg">A replacement for the <paramref name="luauMsg"/> if it needed to be edited.</param>
		/// <returns></returns>
		private static string AssembleRealMessage(string? luauMsg, string? luauTrace, out string? newLuauMsg) {
			newLuauMsg = null;
			if (luauMsg != null && luauTrace != null) {
				luauMsg = luauMsg.Trim();
				luauTrace = luauTrace.Trim();
				if (luauMsg.EndsWith(luauTrace)) {
					newLuauMsg = luauMsg[..^luauTrace.Length];
				}
				return $"{luauMsg.Trim()}\n{luauTrace.Trim()}";
			} else if (luauMsg == null && luauTrace != null) {
				return $"An error has occurred.\n{luauTrace.Trim()}";
			} else if (luauMsg != null && luauTrace == null) {
				return luauMsg.Trim();
			} else {
				return "An error has occurred in Luau.";
			}
		}

		/// <inheritdoc cref="LuauStatusException"/>
		public LuauStatusException(LuauStatus status, string? message, string? trace) : base(AssembleRealMessage(message, trace, out string? correctedMessage)) {
			Status = status;
			LuauMessage = correctedMessage ?? message;
			LuauStackTrace = trace;
		}

	}
}
