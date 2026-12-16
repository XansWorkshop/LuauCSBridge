using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;

using Luau.API.Access;
using Luau.API.Delegates;
using Luau.Implementation.Wrapper;
using Luau.Implementation.Wrapper.IL;

namespace Luau.API.Types {

	/// <summary>
	/// Represents a Luau function. This function can be kept alive by keeping this instance alive, and where desired, it is possible to
	/// wrap an arbitrary C# <see langword="delegate"/> around this function so that it can be called from C# (or one of the <see cref="Call()"/>
	/// or <see cref="CallReturning{TReturn}()"/> methods can be used).
	/// <para/>
	/// Disposing of this instance will free the reference to the function and to the <see cref="LuauState"/>. If this was the last thing
	/// keeping the <see cref="LuauState"/> alive, it may allow the state to be closed. Note that explicit disposal will cause any delegates
	/// created to raise <see cref="ObjectDisposedException"/> when invoked, so handle with some amount of care.
	/// <para/>
	/// <strong>Note:</strong> Equality with <see cref="StrongFunctionReference"/> will check if the function reference is equal. If a function
	/// has been disposed, it is equal to nothing, not even itself, similarly to <see cref="float.NaN"/> (with the notable exception of equality
	/// with <see langword="null"/> by reference still being correct).
	/// </summary>
	public sealed partial class StrongFunctionReference : IDisposable, IEquatable<StrongFunctionReference> {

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
		/// Returns <see langword="true"/> if this <see cref="StrongFunctionReference"/> is valid, which means its state is alive,
		/// and the reference is not nil.
		/// </summary>
		[MemberNotNullWhen(true, nameof(State), nameof(_state))]
		public bool IsValid => _state != null && _state.IsLive && _ref != 0;

		/// <summary>
		/// The address of this function in unmanaged memory.
		/// </summary>
		public size_t Address => _address;

		/// <summary>
		/// Creates a new <see cref="StrongFunctionReference"/> referencing the provided value at <paramref name="index"/> on the given
		/// <see cref="LuauState"/>'s stack.
		/// </summary>
		/// <param name="state">The state which has the function to store.</param>
		/// <param name="index">The stack index that the function lives on in this state.</param>
		internal unsafe StrongFunctionReference(LuauState state, int index) {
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
		~StrongFunctionReference() => Dispose(false);

		/// <summary>
		/// Pushes this <see cref="StrongFunctionReference"/> onto the stack of the provided <paramref name="state"/>.
		/// Following this, the caller can load any arguments onto the stack and then invoke <see cref="LuauState.PCall(int, int)"/>
		/// to run the function.
		/// <para/>
		/// When provided, it is possible to push the function onto a separate <see cref="LuauState"/> representing a different thread or script.
		/// Passing <see langword="null"/> will use the state that this function was originally created on.
		/// <para/>
		/// <strong>Behavioral notice:</strong> This does <em>not</em> behave like <see cref="LuauState.PushCFunction(LuauCFunction, string, int)"/>;
		/// namely, this does not allocate a new Lua function, and instead pushes it by reference. Notably, this means the environment of the function is not
		/// altered or changed.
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
		/// Invokes this function using no parameters.
		/// </summary>
		/// <returns></returns>
		public void Call() {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				PushToStack();
				State.Call(0, 0);
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Invokes this function using no parameters, with the provided return type.
		/// </summary>
		/// <returns></returns>
		public TReturn? CallReturning<TReturn>() {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				bool isTupleType = ValueTupleAccessor.IsValueTupleType(typeof(TReturn));
				int returnCount = isTupleType ? ValueTupleAccessor.GetValueTupleSize(typeof(TReturn)) : 1;

				PushToStack();
				State.Call(0, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
				} else {
					State.TryToObject(-1, out retval);
				}
				return retval;
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Wraps this function in the provided <c>Func</c> delegate type, allowing it to be invoked from C#.
		/// To return multiple values, the return parameter can be a <see cref="ValueTuple"/> type.
		/// </summary>
		/// <returns></returns>
		public Func<TReturn?> CreateFunc<TReturn>() => CallReturning<TReturn>;

		/// <summary>
		/// Wraps this function in the provided <c>Action</c> delegate type, allowing it to be invoked from C#.
		/// </summary>
		/// <returns></returns>
		public Action CreateAction() => Call;

		/// <summary>
		/// Removes the reference of this <see cref="StrongFunctionReference"/> from the <see cref="LuauState"/>, allowing it to be garbage collected.
		/// This also sets the <see cref="State"/> to <see langword="null"/>.
		/// <para/>
		/// Note that this will invalidate any delegates created from this function as well, causing them to raise <see cref="ObjectDisposedException"/>
		/// when invoked. To avoid this problem, consider allowing this to be garbage collected instead, as the created delegates do keep this object
		/// alive.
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
		public override bool Equals(object? obj) => Equals(obj as StrongFunctionReference);

		/// <inheritdoc/>
		public override int GetHashCode() => _hash;

		/// <inheritdoc/>
		public override string ToString() => _name;

		/// <inheritdoc/>
		public bool Equals(StrongFunctionReference? other) {
			if (other is null) return false;
			if (_state != other._state) return false;
			if (_state == null) return false; // A destroyed function is never equal to anything.
			_state.EnterLock();
			try {
				if (!_state.CheckStack(2)) throw _state.EError("Stack overflow! Unable to allocate enough space to compare the two functions.");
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
		public static bool operator ==(StrongFunctionReference? left, StrongFunctionReference? right) {
			if (left is null && right is null) return true;
			if (left is null || right is null) return false;
			return left.Equals(right);
		}

		/// <nodoc/>
		public static bool operator !=(StrongFunctionReference? left, StrongFunctionReference? right) => !(left == right);
	}
}
