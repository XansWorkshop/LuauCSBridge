using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

using Luau.API.Attributes;
using Luau.API.Delegates;

namespace Luau.API.Types {

	/// <summary>
	/// This type is primarily meant for Luau scripts to use, and is not nearly as useful in C# in most cases. It provides a default
	/// implementation for an event that can be instantiated and fired by a Luau script.
	/// <para/>
	/// It is based on Roblox's <see href="https://create.roblox.com/docs/en-us/reference/engine/classes/BindableEvent">BindableEvent</see>
	/// class, which has a nearly identical API. Unlike Roblox's variation, this allows improved access control via an alternate constructor
	/// that can be used to disable the <see cref="Fire"/> method and instead return a <c>function</c> that fires the event. It also does
	/// not have the same limitations.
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
				return (evt, evt.Fire);
			}else {
				return (evt, null);
			}
		}

		/// <summary>
		/// Can be invoked to raise <see cref="Event"/>. Luau uses <c>:Fire()</c> instead of <c>:Raise()</c>.
		/// </summary>
		/// <param name="args">The arguments to pass into the event.</param>
		public void Fire(params object?[] args) => Event?.Invoke(args);

		[ExposeToLuau("Fire")]
		private void FireLuau(params object?[] args) {
			if (!CanUseFireMethod) throw new InvalidOperationException($"This event is private, and cannot be fired with the :{nameof(Fire)}(...) method");
			Fire(args);
		}

		/// <summary>
		/// The callback delegate for this event.
		/// </summary>
		/// <param name="args"></param>
		public delegate void Callback(params object?[] args);

	}
}
