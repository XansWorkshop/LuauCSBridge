using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Text;

using Luau.Interop.Wrapper;

namespace Luau.API.Types {

	/// <summary>
	/// Represents a Luau function. Note that unlike other Luau objects, there is no data type in C# that can represent a function as
	/// declared by the Luau VM. For this reason, this is instead a handle, which keeps a reference to the <see cref="LuauState"/> that
	/// declared the function, as well as a reference to the function itself.
	/// <para/>
	/// <strong>Note:</strong> Using the represented function requires manual interaction with the Luau stack; there is no way to wrap it into
	/// a C# delegate at this time (such an implementation would impose significant performance drawbacks).
	/// <para/>
	/// Disposing of this instance will free the reference to the function and to the <see cref="LuauState"/>. If this was the last thing
	/// keeping the <see cref="LuauState"/> alive, it may allow the state to be closed.
	/// <para/>
	/// <strong>Note:</strong> Equality with <see cref="LuauFunctionHandle"/> will check if the function reference is equal. If a function
	/// has been disposed, it is equal to nothing, not even itself, similarly to <see cref="float.NaN"/> (with the notable exception of equality
	/// with <see langword="null"/> by reference still being correct).
	/// </summary>
	public sealed class LuauFunctionHandle : IDisposable, IEquatable<LuauFunctionHandle> {

		private int _ref;

		private LuauState? _state;

		private readonly string _name;

		private readonly int _hash;

		private readonly size_t _address;

		/// <summary>
		/// The <see cref="LuauState"/> that owns this function.
		/// </summary>
		public LuauState? State => _state;

		/// <summary>
		/// Returns <see langword="true"/> if this <see cref="LuauFunctionHandle"/> is valid, which means its state is alive,
		/// and the reference is not nil.
		/// </summary>
		[MemberNotNullWhen(true, nameof(State))]
		public bool IsValid => _state != null && _state.IsLive && _ref != 0;

		/// <summary>
		/// The address of this function in unmanaged memory.
		/// </summary>
		public size_t Address => _address;

		/// <summary>
		/// Creates a new <see cref="LuauFunctionHandle"/> referencing the provided value at <paramref name="index"/> on the given
		/// <see cref="LuauState"/>'s stack.
		/// </summary>
		/// <param name="state">The state which has the function to store.</param>
		/// <param name="index">The stack index that the function lives on in this state.</param>
		internal unsafe LuauFunctionHandle(LuauState state, int index) {
			state.EnterLock();
			try {
				if (state.IsFunction(index)) {
					state.PushValue(index);
					_ref = state.Ref();
					_address = (size_t)state.ToPointer(index);
					_name = state.ToStringRich(index, true);
					_hash = HashCode.Combine(_address);
					_state = state;
					state.IncreaseRefCount();
				} else {
					throw new ArgumentException($"Stack index {index} in state {state} is not a function.");
				}
			} finally {
				state.ExitLock();
			}
		}

		/// <nodoc/>
		~LuauFunctionHandle() => Dispose(false);

		/// <summary>
		/// Pushes this <see cref="LuauFunctionHandle"/> onto the stack of the provided <paramref name="state"/>.
		/// Following this, the caller can load any arguments onto the stack and then invoke <see cref="LuauState.PCall(int, int)"/>
		/// to run the function.
		/// <para/>
		/// When provided, it is possible to push the function onto a separate <see cref="LuauState"/> representing a different thread or script.
		/// This is unsafe, as it exposes the context of this script to the other, and should be handled with extreme care. Passing <see langword="null"/>
		/// will use the state that this function was registered to.
		/// </summary>
		/// <param name="state">Optionally, a separate <see cref="LuauState"/> thread to copy the function to, to pass the function between threads.</param>
		public void PushToStack(LuauState? state = null) {
			ObjectDisposedException.ThrowIf(_state == null, this);
			_state.EnterLock();
			try {
				if (!IsValid) {
					throw new InvalidOperationException("This function's parent state has been destroyed, or it is a nil reference.");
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
		/// Removes the reference of this <see cref="LuauFunctionHandle"/> from the <see cref="LuauState"/>, allowing it to be garbage collected.
		/// This also sets the <see cref="State"/> to <see langword="null"/>
		/// </summary>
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
		public override bool Equals(object? obj) => Equals(obj as LuauFunctionHandle);

		/// <inheritdoc/>
		public override int GetHashCode() => _hash;

		/// <inheritdoc/>
		public override string ToString() => _name;

		/// <inheritdoc/>
		public bool Equals(LuauFunctionHandle? other) {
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
		public static bool operator ==(LuauFunctionHandle? left, LuauFunctionHandle? right) {
			if (left is null && right is null) return true;
			if (left is null || right is null) return false;
			return left.Equals(right);
		}

		/// <nodoc/>
		public static bool operator !=(LuauFunctionHandle? left, LuauFunctionHandle? right) => !(left == right);
	}
}
