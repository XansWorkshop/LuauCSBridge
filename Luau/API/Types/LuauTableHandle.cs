using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Text;

using Luau.Native;

namespace Luau.API.Types {

	/// <summary>
	/// Represents a Luau table. Note that unlike other Luau objects, there is no data type in C# that can represent a table as
	/// declared by the Luau VM (while <see cref="Dictionary{TKey, TValue}"/> does get close, it falls apart when you introduce metamethods
	/// into the mix). For this reason, this is instead a handle, which keeps a reference to the <see cref="LuauState"/> that
	/// declared the table, as well as a reference to the table itself.
	/// <para/>
	/// <strong>Note:</strong> Using the represented table requires manual interaction with the Luau stack; there is no way to wrap it into
	/// a C# delegate at this time (such an implementation would impose significant performance drawbacks).
	/// <para/>
	/// Disposing of this instance will free the reference to the table and to the <see cref="LuauState"/>. If this was the last thing
	/// keeping the <see cref="LuauState"/> alive, it may allow the state to be closed.
	/// <para/>
	/// <strong>Note:</strong> Equality with <see cref="LuauTableHandle"/> follows the same rules as it does in Luau, which follows the semantics
	/// of <see cref="LuauState.Equal(int, int)"/> (most notably, the presence of <c>__eq</c> when the tables share a metatable will take precedence,
	/// even if the tables are raw-equal). If a table has been disposed, it is equal to nothing, not even itself, similarly to <see cref="float.NaN"/> 
	/// (with the notable exception of equality with <see langword="null"/> by reference still being correct).
	/// </summary>
	public sealed class LuauTableHandle : IDisposable, IEquatable<LuauTableHandle> {

		private int _ref;

		private LuauState? _state;

		private readonly string _name;

		private readonly int _hash;

		/// <summary>
		/// The <see cref="LuauState"/> that owns this table.
		/// </summary>
		public LuauState? State => _state;

		/// <summary>
		/// Returns <see langword="true"/> if this <see cref="LuauTableHandle"/> is valid, which means its state is alive,
		/// and the reference is not nil.
		/// </summary>
		[MemberNotNullWhen(true, nameof(State))]
		public bool IsValid => _state != null && _state.IsLive && _ref != 0;

		/// <summary>
		/// Creates a new <see cref="LuauTableHandle"/> referencing the provided value at <paramref name="index"/> on the given
		/// <see cref="LuauState"/>'s stack.
		/// </summary>
		/// <param name="state">The state which has the table to store.</param>
		/// <param name="index">The stack index that the table lives on in this state.</param>
		internal LuauTableHandle(LuauState state, int index) {
			state.EnterLock();
			try {
				if (state.IsFunction(index)) {
					state.PushValue(index);
					_ref = state.Ref();
					unsafe {
						_name = $"table @ 0x{(nint)state.ToPointer(index):X16}";
					}
					_hash = HashCode.Combine(state.GetHashCode(), _ref);
					_state = state;
					state.IncreaseRefCount();
				} else {
					throw new ArgumentException($"Stack index {index} in state {state} is not a function.");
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

		/*
		/// <summary>
		/// Attempts to read the contents of this table as an array. This uses <see cref="LuauState.ObjLen(int)"/>,
		/// which reads the real length of the table itself. This ignores <c>__len</c> when defined.
		/// </summary>
		/// <typeparam name="T">The type of value that must be within the table. For reference types, derived types are supported.</typeparam>
		/// <param name="allowNilValues">If <see langword="true"/>, <c>nil</c> is allowed, and is interpreted as <see langword="default"/>.</param>
		/// <param name="useRawAccess">If <see langword="true"/>, <see cref="LuauState.RawGetI"/> is used to get the table value. This can perform significantly better, but does not respect <c>__index</c>.</param>
		/// <exception cref="ObjectDisposedException">This table is not valid.</exception>
		public T?[] ToArrayRaw<T>(bool allowNilValues = false, bool useRawAccess = false) {
			ObjectDisposedException.ThrowIf(_state == null, this);
			_state.EnterLock();
			try {
				if (!_state.CheckStack(1)) {
					throw new LuauStatusException(LuauStatus.ErrorAllocFailed, "Unable to allocate the necessary Luau stack space to iterate over the array.", null);
				}
				_state.GetRef(_ref);
				int length = _state.ObjLen(-1);
				return ToArrayImpl<T>(length, allowNilValues, useRawAccess);
			} finally {
				_state.ExitLock();
			}
		}

		/// <summary>
		/// Attempts to read the contents of this table as an array. This uses <see cref="LuauState.ObjLenOverridable(int)"/>,
		/// which allows the user to declare the length of their table via <c>__len</c>, which might be used for malicious purposes. 
		/// Set <paramref name="maxLength"/> accordingly!
		/// </summary>
		/// <typeparam name="T">The type of value that must be within the table. For reference types, derived types are supported.</typeparam>
		/// <param name="maxLength">The maximum length of the returned table. <strong>Care must be taken when setting this value.</strong> This is your protection against malicious user-provided data!</param>
		/// <param name="allowNilValues">If <see langword="true"/>, <c>nil</c> is allowed, and is interpreted as <see langword="default"/>.</param>
		/// <param name="useRawAccess">If <see langword="true"/>, <see cref="LuauState.RawGetI"/> is used to get the table value. This can perform significantly better, but does not respect <c>__index</c>.</param>
		/// <exception cref="ObjectDisposedException">This table is not valid.</exception>
		public T?[] ToArrayUnsafe<T>(int maxLength, bool allowNilValues = false, bool useRawAccess = false) {
			ObjectDisposedException.ThrowIf(_state == null, this);
			_state.EnterLock();
			try {
				if (!_state.CheckStack(1)) {
					throw new LuauStatusException(LuauStatus.ErrorAllocFailed, "Unable to allocate the necessary Luau stack space to iterate over the array.", null);
				}
				_state.GetRef(_ref);
				int length = _state.ObjLenOverridable(-1);
				length = int.Clamp(length, 0, maxLength);
				return ToArrayImpl<T>(length, allowNilValues, useRawAccess);
			} finally {
				_state.ExitLock();
			}
		}
		*/

#warning TODO: Add methods to convert tables to arrays/dictionaries. This is possible, but tedious and out of scope at the moment.

#if false

		/// <summary>
		/// Reads values from a Luau table. This can read all supported Luau types.
		/// </summary>
		/// <typeparam name="T"></typeparam>
		/// <param name="maxLength"></param>
		/// <param name="allowNilValues"></param>
		/// <param name="useRawAccess"></param>
		/// <returns></returns>
		/// <exception cref="LuauStatusException"></exception>
		/// <exception cref="ArgumentException"></exception>
		[StackTraceHidden]
		private T?[] ToArrayImpl<T>(int? maxLength, bool allowNilValues, bool useRawAccess) {
			if (maxLength.HasValue && maxLength.Value == 0) return [];

			if (!useRawAccess) {
				// When using standard Get(), two stack spaces are needed.
				if (!_state!.CheckStack(3)) {
					throw new LuauStatusException(LuauStatus.ErrorAllocFailed, "Unable to allocate the necessary Luau stack space to iterate over the array.", null);
				}
			} else {
				// But RawGetI() has its index passed in as a method parameter.
				if (!_state!.CheckStack(2)) {
					throw new LuauStatusException(LuauStatus.ErrorAllocFailed, "Unable to allocate the necessary Luau stack space to iterate over the array.", null);
				}
			}

			int length;
			if (maxLength.HasValue) {

			}

			for (int i = 0; i < length; i++) {
				int luauIndex = i + 1;
				if (useRawAccess) {
					LuauType readValue = _state.RawGetI(-1, luauIndex);
					switch (readValue) {
						case LuauType.Nil:
							if (allowNilValues) continue;
							throw new ArgumentException($"Unexpected nil value at table index {luauIndex}.");
						case LuauType.Number:
							
					}
				} else {

				}
			}
		}

#endif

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

		/// <inheritdoc/>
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

		/// <nodoc/>
		public static bool operator ==(LuauTableHandle? left, LuauTableHandle? right) {
			if (left is null && right is null) return true;
			if (left is null || right is null) return false;
			return left.Equals(right);
		}

		/// <nodoc/>
		public static bool operator !=(LuauTableHandle? left, LuauTableHandle? right) => !(left == right);
	}
}
