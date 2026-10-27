using System;
using System.Collections.Generic;
using System.Text;

namespace Luau.Interop.Wrapper.Types {

	/// <summary>
	/// Represents a Luau function on the stack. There is no way to represent a Luau function outside of the Luau VM,
	/// so this object instead holds onto a stack reference (hence being a <see langword="ref struct"/>).
	/// </summary>
	public readonly struct LuauFunction {

		private readonly int _ref;

		private readonly LuauState _state;

		/// <summary>
		/// Creates a new <see cref="LuauFunction"/> referencing the provided value at <paramref name="index"/> on the given
		/// <see cref="LuauState"/>'s stack.
		/// </summary>
		/// <param name="state">The state which has the function to store.</param>
		/// <param name="index">The stack index that the function lives on in this state.</param>
		internal LuauFunction(LuauState state, int index) {
			if (state.IsFunction(index)) {
				state.PushValue(index);
				_state = state;
				_ref = state.Ref();
			} else {
				throw new ArgumentException($"Stack index {index} in state {state} is not a function.");
			}
		}

		/// <summary>
		/// Pushes this <see cref="LuauFunction"/> onto the stack of the provided <paramref name="state"/>.
		/// Following this, the caller can load any arguments onto the stack and then invoke <see cref="LuauState.PCallManaged(int, int)"/>
		/// to run the function.
		/// <para/>
		/// When provided, it is possible to push the function onto a separate <see cref="LuauState"/> representing a different thread or script.
		/// This is unsafe, as it exposes the context of this script to the other, and should be handled with extreme care. Passing <see langword="null"/>
		/// will use the state that this function was registered to.
		/// </summary>
		/// <param name="state">Optionally, a separate <see cref="LuauState"/> thread to copy the function to, to pass the function between threads.</param>
		public void PushToStack(LuauState? state = null) {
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
		/// Removes the reference of this <see cref="LuauFunction"/> from the <see cref="LuauState"/>, allowing it to be garbage collected.
		/// </summary>
		public void Unreference() {
			_state.Unref(_ref);
		}

	}
}
