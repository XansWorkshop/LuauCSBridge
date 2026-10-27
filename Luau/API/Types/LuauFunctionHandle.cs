using System;
using System.Collections.Generic;
using System.Text;

namespace Luau.API.Types {

	/// <summary>
	/// Represents a Luau function on the stack. There is no way to represent a Luau function outside of the Luau VM, so
	/// this object instead tracks a reference registered to its state.
	/// <para/>
	/// <strong>Note:</strong> Using this function requires manual interaction with the Luau stack; there is no way to wrap it into
	/// a C# delegate at this time (such an implementation would impose significant performance drawbacks).
	/// <para/>
	/// When used as a method parameter, a function must be defined. This struct must be made nullable
	/// in order to allow <see langword="nil"/> to be passed. In essence, a non-nullable <see cref="LuauFunctionHandle"/> parameter
	/// will never be <see langword="nil"/>.
	/// <para/>
	/// <strong>YOU MUST TRACK THIS REFERENCE, OR ELSE IT WILL LEAK MEMORY.</strong> When storing it as a field in a class, for instance,
	/// it should implement the <see cref="IDisposable"/> pattern or have a finalizer which calls <see cref="Dispose"/> on this
	/// handle. While valid, this will keep the <see cref="State"/> alive, so not only will the function itself leak, but so will the entire
	/// Luau state. You have been warned!
	/// </summary>
	public struct LuauFunctionHandle : IDisposable {

		private int _ref;

		private LuauState? _state;

		/// <summary>
		/// The <see cref="LuauState"/> that owns this function.
		/// </summary>
		public readonly LuauState? State => _state;

		/// <summary>
		/// Returns <see langword="true"/> if this <see cref="LuauFunctionHandle"/> is valid, which means its state is alive,
		/// and the reference is not nil.
		/// </summary>
		public readonly bool IsValid => _state != null && _state.IsLive && _ref != 0;

		/// <summary>
		/// Creates a new <see cref="LuauFunctionHandle"/> referencing the provided value at <paramref name="index"/> on the given
		/// <see cref="LuauState"/>'s stack.
		/// </summary>
		/// <param name="state">The state which has the function to store.</param>
		/// <param name="index">The stack index that the function lives on in this state.</param>
		internal LuauFunctionHandle(LuauState state, int index) {
			if (state.IsFunction(index)) {
				state.PushValue(index);
				_state = state;
				_ref = state.Ref();
				state.IncreaseRefCount();
			} else {
				throw new ArgumentException($"Stack index {index} in state {state} is not a function.");
			}
		}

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
		public readonly void PushToStack(LuauState? state = null) {
			ObjectDisposedException.ThrowIf(_state == null, this);
			if (!IsValid) {
				throw new InvalidOperationException("This function's parent state has been destroyed, or it is a nil reference.");
			}
			if (_state != state && state != null) {
				// Here at Xan's Workshop, we rarely let you shoot yourself in the foot.
				// Handle this capability with pride.
				_state.GetRef(_ref);
				_state.XMove(state, 1);
			} else {
				_state.GetRef(_ref);
			}
		}

		/// <summary>
		/// Removes the reference of this <see cref="LuauFunctionHandle"/> from the <see cref="LuauState"/>, allowing it to be garbage collected.
		/// This also sets the <see cref="State"/> to <see langword="null"/>
		/// </summary>
		public void Dispose() {
			ObjectDisposedException.ThrowIf(_state == null, this);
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
	}
}
