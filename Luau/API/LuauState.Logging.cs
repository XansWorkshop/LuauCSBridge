using System;
using System.Collections.Generic;
using System.Text;

using Luau.API.Debugging;

namespace Luau.API {
	partial class LuauState {

		/// <summary>
		/// This event is fired after <see cref="OnLogAny"/> if the message is a print message.
		/// <para/>
		/// Consider using <see cref="AssembleDefaultLogMessageFormat(LogKind, string?, string?, int, string)"/>
		/// </summary>
		public static event LogCallback? OnLogPrint;

		/// <summary>
		/// This event is fired after <see cref="OnLogAny"/> if the message is a warning message.
		/// <para/>
		/// Consider using <see cref="AssembleDefaultLogMessageFormat(LogKind, string?, string?, int, string)"/>
		/// </summary>
		public static event LogCallback? OnLogWarning;

		/// <summary>
		/// This event is fired after <see cref="OnLogAny"/> if the message is an error message.
		/// <para/>
		/// Consider using <see cref="AssembleDefaultLogMessageFormat(LogKind, string?, string?, int, string)"/>
		/// </summary>
		public static event LogCallback? OnLogError;

		/// <summary>
		/// This event is fired when logging anything.
		/// <para/>
		/// Consider using <see cref="AssembleDefaultLogMessageFormat(LogKind, string?, string?, int, string)"/>
		/// </summary>
		public static event LogCallback? OnLogAny;

		/// <summary>
		/// The delegate which represents a logging event.
		/// </summary>
		/// <param name="state"></param>
		/// <param name="kind"></param>
		/// <param name="message"></param>
		/// <param name="where"></param>
		public delegate void LogCallback(LuauState state, LogKind kind, string message, LuauDebugInfo where);

		/// <summary>
		/// Invokes all relevant log events.
		/// </summary>
		/// <param name="state">The <see cref="LuauState"/> emitting the log.</param>
		/// <param name="kind">The kind of message that is being logged.</param>
		/// <param name="message">The plain message text.</param>
		/// <param name="where">Debug info used to include the location of the call to <c>print</c>/<c>warn</c>/<c>error</c></param>
		private static void InvokeLog(LuauState state, LogKind kind, string message, LuauDebugInfo where) {
			OnLogAny?.Invoke(state, kind, message, where);
			switch (kind) {
				case LogKind.Print:
					OnLogPrint?.Invoke(state, kind, message, where);
					return;
				case LogKind.Warning:
					OnLogWarning?.Invoke(state, kind, message, where);
					return;
				case LogKind.Error:
					OnLogError?.Invoke(state, kind, message, where);
					return;
			}
		}

		/// <summary>
		/// A helper method which assembles the "default" form of log message.
		/// </summary>
		/// <param name="kind">The kind of log message. This determines the prefix of <c>[INFO]</c>, <c>[WARN]</c>, or <c>[ERROR]</c></param>
		/// <param name="programName">The name of the luau file where the log message was sent from, or <see langword="null"/> if this information is not available.</param>
		/// <param name="functionName">The name of the function where the log message was sent from, or <see langword="null"/> if this information is not available.</param>
		/// <param name="lineNumber">The line number where the log message was sent from, or <see langword="null"/> if this information is not available.</param>
		/// <param name="message">The contents of the message.</param>
		/// <returns></returns>
		public static string AssembleDefaultLogMessageFormat(LogKind kind, string? programName, string? functionName, int lineNumber, string message) {
			string prefix = kind switch {
				LogKind.Print => "INFO",
				LogKind.Warning => "WARNING",
				LogKind.Error => "ERROR",
				_ => "UHHH"
			};
			if (programName == null && functionName == null && lineNumber == 0) {
				return $"[{prefix}] {message}";
			}
			if (programName != null) {
				if (functionName != null) {
					return $"[{prefix}] {programName}:[function {functionName}]:{lineNumber}: {message}";
				} else {
					return $"[{prefix}] {programName}:{lineNumber}: {message}";
				}
			} else {
				if (functionName != null) {
					return $"[{prefix}] <?>:[function {functionName}]:{lineNumber}: {message}";
				} else {
					return $"[{prefix}] <?>:{lineNumber}: {message}";
				}
			}
		}

		/// <summary>
		/// The kind of message that is used in <see cref="OnLogAny"/>
		/// </summary>
		public enum LogKind {

			/// <summary>
			/// This message came from calling <c>print</c>
			/// </summary>
			Print,

			/// <summary>
			/// This message came from calling <c>warn</c>
			/// </summary>
			Warning,

			/// <summary>
			/// This message came from calling <c>error</c>, or from an actual error that was raised.
			/// </summary>
			Error

		}

	}
}
