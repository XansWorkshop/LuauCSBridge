using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.Intrinsics.X86;
using System.Text;

using Luau.Native;

namespace Luau.API.Types {

	/// <summary>
	/// Represents a Luau table. Note that unlike other Luau objects, there is no data type in C# that can represent a table as
	/// declared by the Luau VM (while <see cref="Dictionary{TKey, TValue}"/> does get close, it falls apart when you introduce metamethods
	/// into the mix). For this reason, this is instead a handle, which keeps a reference to the <see cref="LuauState"/> that
	/// declared the table, as well as a reference to the table itself.
	/// <para/>
	/// Disposing of this instance will free the reference to the table and to the <see cref="LuauState"/>. If this was the last thing
	/// keeping the <see cref="LuauState"/> alive, it may allow the state to be closed.
	/// <para/>
	/// <strong>Note:</strong> Equality with <see cref="LuauTableHandle"/> follows the same rules as it does in Luau, which follows the semantics
	/// of <see cref="LuauState.Equal(int, int)"/> (most notably, the presence of <c>__eq</c> when the tables share a metatable will take precedence,
	/// even if the tables are raw-equal). If a table has been disposed, it is equal to nothing, not even itself, similarly to <see cref="float.NaN"/> 
	/// (with the notable exception of equality with <see langword="null"/> by reference still being correct).
	/// </summary>
	public sealed class LuauTableHandle : IDisposable, IEquatable<LuauTableHandle>, IEnumerable<(object key, object? value)> {

		private int _ref;

		private LuauState? _state;

		private readonly string _name;

		private readonly int _hash;

		private readonly size_t _address;

		/// <summary>
		/// The <see cref="LuauState"/> that owns this table.
		/// </summary>
		public LuauState? State => _state;

		/// <summary>
		/// Returns <see langword="true"/> if this <see cref="LuauTableHandle"/> is valid, which means its state is alive,
		/// and the reference is not nil.
		/// </summary>
		[MemberNotNullWhen(true, nameof(State), nameof(_state))]
		public bool IsValid => _state != null && _state.IsLive && _ref != 0;

		/// <summary>
		/// Returns the address of this table in unmanaged memory.
		/// </summary>
		public size_t Address => _address;

		/// <summary>
		/// Creates a new <see cref="LuauTableHandle"/> referencing the provided value at <paramref name="index"/> on the given
		/// <see cref="LuauState"/>'s stack.
		/// </summary>
		/// <param name="state">The state which has the table to store.</param>
		/// <param name="index">The stack index that the table lives on in this state.</param>
		internal unsafe LuauTableHandle(LuauState state, int index) {
			state.EnterLock();
			try {
				if (state.IsTable(index)) {
					state.PushValue(index);
					_ref = state.Ref();
					_address = (size_t)state.ToPointer(index);
					_name = $"table @ 0x{_address:X16}";
					_hash = HashCode.Combine(_address);
					_state = state;
					state.IncreaseRefCount();
				} else {
					throw new ArgumentException($"Stack index {index} in state {state} is not a table.");
				}
			} finally {
				state.ExitLock();
			}
		}
		~LuauTableHandle() => Dispose(false);

		/// <summary>
		/// Pushes this <see cref="LuauTableHandle"/> onto the stack of the provided <paramref name="state"/>.
		/// <para/>
		/// When provided, it is possible to push the table onto a separate <see cref="LuauState"/> representing a different thread or script.
		/// This is unsafe, as it exposes the context of this script to the other, and should be handled with extreme care. Passing <see langword="null"/>
		/// will use the state that this table was registered to.
		/// </summary>
		/// <param name="state">Optionally, a separate <see cref="LuauState"/> thread to copy the function to, to pass the function between threads.</param>
		public void PushToStack(LuauState? state = null) {
			ObjectDisposedException.ThrowIf(_state == null, this);
			_state.EnterLock();
			try {
				if (!IsValid) {
					throw new InvalidOperationException("This table's parent state has been destroyed, or it is a nil reference.");
				}
				if (_state != state && state != null) {
					// Here at Xan's Workshop, we rarely let you shoot yourself in the foot.
					// Handle this capability with pride.
					state.EnterLock();
					try {
						_state.GetRef(_ref);
						_state.XMove(state, 1);
					} finally {
						state.ExitLock();
					}
				} else {
					_state.GetRef(_ref);
				}
			} finally {
				_state.ExitLock();
			}
		}

		/// <summary>
		/// Returns the length of this table. 
		/// <para/>
		/// If <paramref name="allowCustomLength"/> is <see langword="false"/>, standard Lua semantics apply. In this case, the length of the array 
		/// is the highest integer index that is continuous down to index [1] (Lua arrays start at 1, not 0). So for example, {"a", "b", nil, "d"} 
		/// has a length of 2.
		/// <para/>
		/// If <paramref name="allowCustomLength"/> is <see langword="true"/>, and if the table has a <c>__len</c> metatable field, then that field
		/// determines the length of the table and overrides all other data. Note that this should be used with caution, as any numeric value can be
		/// placed here, including out-of-range values or excessively large values.
		/// </summary>
		/// <param name="allowCustomLength"></param>
		/// <returns></returns>
		public int GetLength(bool allowCustomLength) {
			ObjectDisposedException.ThrowIf(_state == null, this);
			_state.EnterLock();
			try {
				int ret;
				_state.GetRef(_ref);
				if (allowCustomLength) {
					ret = _state.ObjLenOverridable(-1);
				} else {
					ret = _state.ObjLen(-1);
				}
				_state.Pop();
				return ret;
			} finally {
				_state.ExitLock();
			}
		}

		/// <summary>
		/// Returns a <see cref="TableEnumerator"/> which can be used to iterate over this table like <c>pairs</c> does in Lua.
		/// </summary>
		/// <param name="allowIterMetamethod">If <see langword="true"/> the <c>__iter</c> metamethod will be used instead of <c>pairs</c>, when available.</param>
		/// <returns></returns>
		public TableEnumerator GetEnumerator(bool allowIterMetamethod = false) {
			// if (allowIterMetamethod) throw new NotImplementedException("__iter usage is not yet implemented.");
			return new TableEnumerator(this);
		}

		IEnumerator<(object key, object? value)> IEnumerable<(object key, object? value)>.GetEnumerator() => GetEnumerator(true);

		IEnumerator IEnumerable.GetEnumerator() => GetEnumerator(true);

		public void Dispose() {
			GC.SuppressFinalize(this);
			Dispose(true);
		}

		private void Dispose(bool disposing) {
			if (disposing) {
				ObjectDisposedException.ThrowIf(_state == null, this);
			} else {
				// Don't throw if we are in GC. Though this is technically an error, still...
				if (_state == null) return;
			}
			LuauState state = _state;
			state.EnterLock();
			try {
				state.Unref(_ref);
				state.DecrementRefCount();
				if (!state.IsLive) {
					_state = null!;
					_ref = LuauState.LUA_REFNIL;
				}
			} finally {
				state.ExitLock();
			}
		}

		/// <inheritdoc/>
		public override bool Equals(object? obj) => Equals(obj as LuauTableHandle);

		/// <inheritdoc/>
		public override int GetHashCode() => _hash;

		/// <summary>
		/// Outputs the address of this table, like <c>table @ 0x0123456789ABCDEF</c>
		/// </summary>
		/// <returns></returns>
		public override string ToString() => _name;

		/// <inheritdoc/>
		public bool Equals(LuauTableHandle? other) {
			if (other is null) return false;
			if (_state != other._state) return false;
			if (_state == null) return false; // A destroyed function is never equal to anything.
			_state.EnterLock();
			try {
				_state.CheckStack(2);
				_state.GetRef(_ref);
				_state.GetRef(other._ref);
				bool equal = _state.Equal(-1, -2);
				_state.Pop(2);
				return equal;
			} finally {
				_state.ExitLock();
			}
		}

		/// <summary>
		/// The same as using <see cref="LuauState.RawEqual(int, int)"/> on this table and the other.
		/// Raw equality is Luau's equivalent of C# reference equality.
		/// </summary>
		/// <param name="other"></param>
		/// <returns></returns>
		public bool RawEquals(LuauTableHandle? other) {
			if (other is null) return false;
			if (_state != other._state) return false;
			if (_state == null) return false; // A destroyed function is never equal to anything.
			_state.EnterLock();
			try {
				_state.CheckStack(2);
				_state.GetRef(_ref);
				_state.GetRef(other._ref);
				bool equal = _state.RawEqual(-1, -2);
				_state.Pop(2);
				return equal;
			} finally {
				_state.ExitLock();
			}
		}

		/// <nodoc/>
		public static bool operator ==(LuauTableHandle? left, LuauTableHandle? right) {
			if (left is null && right is null) return true;
			if (left is null || right is null) return false;
			return left.Equals(right);
		}

		/// <nodoc/>
		public static bool operator !=(LuauTableHandle? left, LuauTableHandle? right) => !(left == right);

		/// <summary>
		/// An enumerator which enumerates over the contents of this table.
		/// </summary>
		public struct TableEnumerator : IEnumerator<(object key, object? value)> {

			public readonly (object key, object? value) Current => _current;
			readonly object IEnumerator.Current => _current;

			private (object key, object? value) _current;

			private readonly LuauTableHandle _table;

			private readonly LuauState _state;

			private int _luauRefOfCurrent;

			internal TableEnumerator(LuauTableHandle table) {
				_table = table;
				_state = table._state!;
				_state.IncreaseRefCount();
			}

			public bool MoveNext() {
				ObjectDisposedException.ThrowIf(_table._state != _state, this);
				_state.EnterLock();
				try {
					if (_luauRefOfCurrent == LuauState.LUA_REFNIL) {
						// Make a dummy table to store the key/value.
						// This is Luau's copy of _current. This prevents the need to extract the value from Luau
						// and then push it back onto the Luau stack from C# (which is slower than just keeping it there as it is)
						_state.NewArray(2);
						_luauRefOfCurrent = _state.Ref();
					}

					// Push table, then get key from the last value of _current
					_table.PushToStack();
					_state.GetRef(_luauRefOfCurrent);
					_state.RawGetI(-1, 1); // On the first iteration this will be nil, which is how iteration is started.
					_state.Replace(-2); // Replace the _luauRefOfCurrent table on the stack so its after the iterated table.

					if (_state.Next(-2)) {
						// Key and value were pushed onto the stack.
						int keyIdx = _state.ToAbsStackIndex(-2);
						int valueIdx = _state.ToAbsStackIndex(-1);
						_current = (
							_state.ToObject(keyIdx)!,
							_state.ToObject(valueIdx)
						);

						// Store in Luau's copy of _current:
						_state.GetRef(_luauRefOfCurrent);
						int luauCurrentIdx = _state.GetTop();
						_state.PushValue(keyIdx);
						_state.RawSetI(luauCurrentIdx, 1);
						_state.PushValue(valueIdx);
						_state.RawSetI(luauCurrentIdx, 2);
						_state.Pop();

						// Pop the array, key, and value off of the stack.
						_state.Pop(3);
						return true;
					} else {
						_current = default;
						_state.Pop(); // Remove array
						return false;
					}
				} finally {
					_state.ExitLock();
				}
			}

			public void Reset() {
				throw new NotSupportedException();
			}

			public readonly void Dispose() {
				_state.Unref(_luauRefOfCurrent);
				_state.DecrementRefCount();
			}

		}
	}
}
