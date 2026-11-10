using System;
using System.Collections.Generic;
using System.Text;

using Luau.Interop.Attributes;
using Luau.Native;

namespace Luau.API.Types {

	/// <summary>
	/// This is a helper type which represents an event in Luau.
	/// <para/>
	/// Its functionality is strongly inspired by Roblox's <c>RBXScriptSignal</c> type, and it has a similar API. In Luau,
	/// code can use <c>event:Connect(function() ... end)</c>. To disconnect an event, the same function must be passed.
	/// </summary>
	[ExposeToLuau]
	public sealed class LuauEvent {

		/// <summary>
		/// The name of this event.
		/// </summary>
		[LuauProperty]
		public string Name { get; }

		private readonly HashSet<LuauFunctionHandle> _functions = [];

		/// <summary>
		/// Create a new event with a specific name.
		/// </summary>
		/// <param name="name"></param>
		[LuauConstructor]
		public LuauEvent(string name) {
			ArgumentException.ThrowIfNullOrWhiteSpace(name);
			Name = name;
		}

		/// <summary>
		/// Register a function to be invoked when the event is raised.
		/// </summary>
		/// <param name="callback"></param>
		/// <exception cref="ArgumentException"></exception>
		[LuauMethod]
		public void Connect(LuauFunctionHandle callback) {
			if (!_functions.Add(callback)) {
				throw new ArgumentException($"The provided function {callback} was already connected to event {Name}.");
			}
		}

		/// <summary>
		/// Unregister a function from being invoked when the event is raised.
		/// </summary>
		/// <param name="callback"></param>
		/// <exception cref="ArgumentException"></exception>
		[LuauMethod]
		public void Disconnect(LuauFunctionHandle callback) {
			if (!_functions.Remove(callback)) {
				throw new ArgumentException($"The provided function {callback} was not connected to event {Name}.");
			}
		}

		/// <summary>
		/// Invoke this event manually using a Luau state. This should be provided with a delegate which pushes values to the Luau stack.
		/// <para/>
		/// <paramref name="prepBeforeCall"/> should be used to set up the <see cref="LuauState"/> by pushing all arguments onto the stack.
		/// Once completed, the arguments are duplicated and used to invoke every subscribed function. The number of arguments is discerned
		/// via the stack itself, and so you should just push the values you want to send.
		/// <para/>
		/// Ideally, the provided delegate should be <see langword="static"/>, and should use <paramref name="data"/> for stateful information,
		/// typically in the form of some <see cref="ValueTuple"/>.
		/// </summary>
		/// <param name="state">The state to call the function on.</param>
		/// <param name="prepBeforeCall">The preparation delegate which should push objects onto the Luau stack.</param>
		/// <param name="data">Custom data to provide into <paramref name="prepBeforeCall"/>'s own <c>data</c> parameter.</param>
		/// <exception cref="AggregateException">One or more errors occurred in a callback.</exception>
		public void Invoke(LuauState state, InvocationPreparationCallback prepBeforeCall, object? data = null) {
			int oldTop = state.GetTop();
			prepBeforeCall(state, data);
			int newTop = state.GetTop();
			int argCount = newTop - oldTop;
			List<LuauStatusException> errors = new List<LuauStatusException>(_functions.Count);
			foreach (LuauFunctionHandle handle in _functions) {
				if (handle.IsValid) {
					// Re-push all the arguments.
					state.CheckStack(argCount + 1);
					handle.PushToStack(state);
					for (int i = 1; i <= argCount; i++) {
						state.PushValue(oldTop + i);
					}
					LuauStatus status = state.PCallRich(argCount, 0, out string? errorMessage, out string? debugTrace);
					if (status != LuauStatus.OK) {
						LuauStatusException error = new LuauStatusException(status, errorMessage, debugTrace);
						errors.Add(error);
					}
				}
			}
			state.SetTop(oldTop);
			if (errors.Count > 0) {
				throw new AggregateException("One or more Luau errors have occurred.", errors);
			}
		}

		/// <inheritdoc/>
		public override string ToString() {
			return $"{nameof(LuauEvent)}[{nameof(Name)}={Name}]";
		}

		/// <summary>
		/// See <see cref="Invoke"/>.
		/// </summary>
		/// <param name="state">The <see cref="LuauState"/> to push all function arguments to.</param>
		/// <param name="data">Custom data provided so that this delegate can ideally be static.</param>
		/// <returns></returns>
		public delegate void InvocationPreparationCallback(LuauState state, object? data);

		/// <summary>
		/// Represents a connection to an event.
		/// </summary>
		[ExposeToLuau]
		public sealed class Connection {

			

		}
	}
}
