using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

using Luau.API.Access;
using Luau.API.Attributes;
using Luau.API.Delegates;
using Luau.Implementation.Wrapper;
using Luau.Implementation.Wrapper.TypeManagement;

namespace Luau.API.Types {

	/// <summary>
	/// Represents a subscription to an event provided by <see cref="EventHandle"/>. This type is created in <see cref="EventHandle.Connect"/>
	/// and provides the <see cref="Disconnect"/> method which is used to unsubscribe the event handler in question. This is an opaque type which
	/// is intended to control which scripts have the ability to unsubscribe a handler to prevent unwanted interference.
	/// </summary>
	[ExposeToLuau]
	public sealed class EventConnection {

		private Action? _disconnect;

		private readonly Lock _disconnectLock = new Lock();

		/// <summary>
		/// Whether the event is currently connected. Set to false once <see cref="Disconnect"/> has been called on any
		/// instance equal to this connection.
		/// </summary>
		[ExposeToLuau]
		public bool IsConnected => _disconnect != null;

		/// <summary>
		/// Create a new <see cref="EventConnection"/> which invokes the provided <paramref name="disconnect"/> action when
		/// <see cref="Disconnect"/> is called.
		/// </summary>
		/// <param name="disconnect"></param>
		public EventConnection(Action disconnect) {
			_disconnect = disconnect;
		}

		/// <summary>
		/// Disconnects this connection, unsubscribing the callback from the event.
		/// </summary>
		[ExposeToLuau]
		public void Disconnect() {
			lock (_disconnectLock) {
				if (_disconnect != null) {
					_disconnect();
					_disconnect = null;
				} else {
					throw new InvalidOperationException($"This {nameof(EventConnection)} has already been disconnected.");
				}
			}
		}

	}
}
