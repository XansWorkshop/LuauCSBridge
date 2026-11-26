using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

using Luau.API.Delegates;
using Luau.Implementation.Attributes;

namespace Luau.API.Types {

	/// <summary>
	/// A special type which wraps an event that can be fired purely within Luau.
	/// </summary>
	[ExposeToLuau]
	public sealed class CustomEvent {

		/// <summary>
		/// The event that is exposed to Luau.
		/// </summary>
		[ExposeToLuau]
		public event Callback? Event;

		/// <summary>
		/// If false, the event is "private", meaning the creator of the event reserved the right to call it.
		/// Attemtping to use <see cref="Fire"/> will raise an exception instead of working.
		/// </summary>
		[ExposeToLuau]
		public bool CanUseFireMethod { get; }

		/// <summary>
		/// Create a new event. If the event is private, Luau cannot raise it.
		/// </summary>
		/// <param name="isPrivate"></param>
		public CustomEvent(bool isPrivate = false) {
			CanUseFireMethod = !isPrivate;
		}

		[ExposeToLuau(SpecialHandling = ExposeToLuauAttribute.Handling.SupplementalConstructor)]
		private static unsafe (CustomEvent, Callback?) MakeCustomEvent(bool isPrivate = false) {
			if (LuauState.Current == null) throw new InvalidOperationException("This method can only be called from Luau!");

			CustomEvent evt = new CustomEvent(isPrivate);
			if (isPrivate) {
				return (evt, evt.Raise);
			}else {
				return (evt, null);
			}
		}

		/// <summary>
		/// Can be invoked to raise <see cref="Event"/>. Luau uses <c>:Fire()</c> instead of <c>:Raise()</c>.
		/// </summary>
		/// <param name="args">The arguments to pass into the event.</param>
		public void Raise(params object?[] args) => Event?.Invoke(args);

		[ExposeToLuau]
		private void Fire(params object?[] args) {
			if (!CanUseFireMethod) throw new InvalidOperationException($"This event is private, and cannot be fired with the :{nameof(Fire)}(...) method");
			Raise(args);
		}

		/// <summary>
		/// The callback delegate for this event.
		/// </summary>
		/// <param name="args"></param>
		public delegate void Callback(params object?[] args);

	}
}
