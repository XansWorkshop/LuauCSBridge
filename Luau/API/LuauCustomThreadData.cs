using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Text;
using System.Threading;

namespace Luau.API {

	/// <summary>
	/// A block of data used by the C# system to associate managed values with a <see cref="LuauState"/>.
	/// This occupies its thread data slot.
	/// </summary>
	public sealed class LuauCustomThreadData {

		/// <summary>
		/// The name of this thread.
		/// </summary>
		public string Name { get; set; } = string.Empty;

		/// <summary>
		/// The script associated with this state, if one is associated with it.
		/// </summary>
		public LuauScript? Script { get; set; }

		/// <summary>
		/// Stores the string being printed.
		/// </summary>
		public StringBuilder PrintBuffer { get; } = new StringBuilder();

		/// <summary>
		/// The <see cref="Lock"/> used to prevent concurrent access to a specific state.
		/// </summary>
		[AllowNull]
		internal Lock StateLock { get; private set; }

		/// <summary>
		/// The amount of things that hold a reference to a <see cref="LuauState"/>.
		/// </summary>
		public int RefCount { get; private set; }

		/// <summary>
		/// The parent of this <see cref="LuauState"/>, if this is a child thread.
		/// </summary>
		public LuauState? Parent { get; init; }

		/// <summary>
		/// The actual storage for <see cref="StoreCustomData(string, string, object?)"/>
		/// </summary>
		private readonly Dictionary<string, Dictionary<string, object>> _customData = [];

		/// <summary>
		/// Stores custom data in this <see cref="LuauCustomThreadData"/>. It can be accessed from any <see cref="LuauState"/>
		/// created with the same pointer to the underlying C++ object.
		/// <para/>
		/// In general, you should set the <paramref name="value"/> to some object that stores fields or properties of your data,
		/// as this will be significantly faster than using this custom datablock more like a Lua table.
		/// </summary>
		/// <param name="database">A key for the "database" to use. Typically, this is some unique identifier. In <em>The Conservatory</em>, this is the mod's ID.</param>
		/// <param name="key">The string key that is associated with the custom data.</param>
		/// <param name="value">The value to store, or <see langword="null"/> to remove it.</param>
		public void StoreCustomData(string database, string key, object? value) {
			ArgumentException.ThrowIfNullOrWhiteSpace(database);
			ArgumentException.ThrowIfNullOrWhiteSpace(key);
			if (!_customData.TryGetValue(database, out Dictionary<string, object>? storage)) {
				storage = [];
				_customData[database] = storage;
			}
			if (value != null) {
				storage[key] = value;
			} else {
				storage.Remove(key);
			}
		}

		/// <summary>
		/// Reads custom data in this <see cref="LuauCustomThreadData"/>. It can be accessed from any <see cref="LuauState"/>
		/// created with the same pointer to the underlying C++ object. Returns <see langword="null"/> if no such database or key exists.
		/// </summary>
		/// <param name="database">A key for the "database" to use. Typically, this is some unique identifier. In <em>The Conservatory</em>, this is the mod's ID.</param>
		/// <param name="key">The string key that is associated with the custom data.</param>
		public object? GetCustomData(string database, string key) {
			// No TryGet because setting to null is removal.
			ArgumentException.ThrowIfNullOrWhiteSpace(database);
			ArgumentException.ThrowIfNullOrWhiteSpace(key);
			if (!_customData.TryGetValue(database, out Dictionary<string, object>? storage)) {
				return null;
			}
			storage.TryGetValue(key, out object? value);
			return value;
		}

		/// <summary>
		/// Called by the <see cref="LuauState"/> constructor. This increments the reference count and, if <see langword="null"/>, sets <see cref="StateLock"/>.
		/// </summary>
		internal void InitializeReference() {
			RefCount++;
			StateLock ??= new Lock();
		}

		/// <summary>
		/// Disposes of the data in this object. Returns <see langword="true"/> if this is the last known reference to the state,
		/// and as such it should be closed.
		/// </summary>
		internal bool Destroy() {
			RefCount--;
			return RefCount == 0;
		}
	}
}
