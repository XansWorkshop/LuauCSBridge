using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

using Luau.API.Access;
using Luau.API.Attributes;
using Luau.Native;

namespace Luau.API.Types {

	/// <summary>
	/// This is a wrapper around a C# event that enables the Lua API to subscribe to it and unsubscribe from it.
	/// <para/>
	/// When an <see cref="EventHandle"/> is exposed by <see cref="MemberAccessMarshal.OnMemberGet(Type, string, out RejectionReason)"/>,
	/// this is the actual instance that gets passed to Luau when a script accesses the event like <c>someInstance.YourEventHere</c>.
	/// For this reason, you typically do not need to create this unless you are manually returning the event reference from a C function.
	/// <para/>
	/// Likewise, you'll rarely need to accept this type as a parameter, unless for some reason you want to accept an event in a function.
	/// <para/>
	/// This follows a model similar to Roblox's <c>RBXScriptSignal</c>, wherein a <c>Connect</c> method subscribes
	/// a Luau function and returns an <see cref="EventConnection"/> which is used to disconnect (unsubscribe) the
	/// event handler.
	/// </summary>
	[ExposeToLuau]
	public sealed class EventHandle {

		/// <summary>
		/// The event that this represents.
		/// </summary>
		public readonly EventInfo @event;

		/// <summary>
		/// The instance that this event is a part of, or <see langword="null"/> if it is static.
		/// </summary>
		public readonly object? target;

		/// <summary>
		/// Creates an <see cref="EventHandle"/> wrapping a C# <see langword="event"/>. Connecting to this event will register a callback
		/// with it.
		/// </summary>
		/// <param name="event">The event to represent.</param>
		/// <param name="target">The instance that the represented event is a part of, or <see langword="null"/> if the event is static.</param>
		public EventHandle(EventInfo @event, object? target) {
			ArgumentNullException.ThrowIfNull(@event);
			this.@event = @event;
			this.target = target;
		}

		/// <summary>
		/// A utility method which wraps a <see langword="static"/> named event found via reflection.
		/// </summary>
		/// <typeparam name="TSelf">The type that the event belongs to.</typeparam>
		/// <param name="name">The name of the event to find.</param>
		/// <param name="allowPrivate">If <see langword="true"/>, the event can be found even if it is private.</param>
		/// <returns></returns>
		/// <exception cref="MissingMemberException">There is no <see cref="EventInfo"/> found on the given type <typeparamref name="TSelf"/> with the given <paramref name="name"/>.</exception>
		public static EventHandle FromEvent<TSelf>(string name, bool allowPrivate = false) {
			BindingFlags flags = BindingFlags.Public | BindingFlags.Static;
			if (allowPrivate) flags |= BindingFlags.NonPublic;
			return new EventHandle(typeof(TSelf).GetEvent(name, flags) ?? throw new MissingMemberException(typeof(TSelf).FullName, name), null);
		}

		/// <summary>
		/// A utility method which wraps a named event found via reflection.
		/// </summary>
		/// <typeparam name="TSelf">The type that the event belongs to.</typeparam>
		/// <param name="instance">The instance of </param>
		/// <param name="name">The name of the event to find.</param>
		/// <param name="allowPrivate">If <see langword="true"/>, the event can be found even if it is private.</param>
		/// <returns></returns>
		/// <exception cref="MissingMemberException">There is no <see cref="EventInfo"/> found on the given type <typeparamref name="TSelf"/> with the given <paramref name="name"/>.</exception>
		public static EventHandle FromEvent<TSelf>(TSelf instance, string name, bool allowPrivate = false) {
			BindingFlags flags = BindingFlags.Public | BindingFlags.Instance;
			if (allowPrivate) flags |= BindingFlags.NonPublic;
			return new EventHandle(typeof(TSelf).GetEvent(name, flags) ?? throw new MissingMemberException(typeof(TSelf).FullName, name), instance);
		}

		/// <summary>
		/// Connect the provided <see cref="StrongFunctionReference"/> to be invoked when the represented event fires.
		/// </summary>
		/// <param name="function"></param>
		/// <returns></returns>
		[ExposeToLuau]
		public EventConnection Connect(StrongFunctionReference function) {
			Delegate connectedDelegate = function.CreateDelegate(@event.EventHandlerType!);
			@event.AddEventHandler(target, connectedDelegate);
			EventHandle self = this;
			return new EventConnection(delegate {
				self.@event.RemoveEventHandler(self.target, connectedDelegate);
			});
		}
	}
}
