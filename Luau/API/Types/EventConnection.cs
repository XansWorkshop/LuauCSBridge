using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

using Luau.API.Access;
using Luau.API.Delegates;
using Luau.Implementation.Attributes;
using Luau.Implementation.Wrapper;
using Luau.Implementation.Wrapper.TypeManagement;

namespace Luau.API.Types {

	/// <summary>
	/// Represents a connection to a <see cref="EventHandle"/>. This connection allows disconnecting the event. It can be collected
	/// or destroyed without disconnecting, which will intentionally leak it, removing any possible way to disconnect an event
	/// handler in the process.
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

		internal EventConnection(Action disconnect) {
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
					throw new InvalidOperationException("This connection has already been disconnected.");
				}
			}
		}

	}
}
