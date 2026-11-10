using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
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
	public sealed class LuauTableHandle : IDisposable, IEquatable<LuauTableHandle>, IEnumerable<ReadOnlySpan<object?>> {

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

		/// <nodoc/>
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
		/// This is an alternative to <see cref="GetEnumerator(bool)"/>. In this iterator, the result values may be pushed onto the
		/// Luau stack for interaction after calling <see cref="TableIteratorPureLuau.MoveNext"/>.
		/// <para/>
		/// This performs better than its counteraprt, especially if only some values need to be read in C#, but requires managing the Luau stack yourself.
		/// </summary>
		/// <returns></returns>
		public TableIteratorPureLuau GetPureLuauIterator() {
			return new TableIteratorPureLuau(this);
		}

		/// <summary>
		/// Returns a <see cref="TableEnumerator"/> which can be used to iterate over this table like <c>next</c> does in Lua.
		/// When possible and desired, this is even capable of using the custom <c>__iter</c> metamethod on user-defined tables.
		/// <para/>
		/// Note that this method can be somewhat slow due to conversion overhead from Luau to C#.
		/// </summary>
		/// <param name="allowIterMetamethod">If <see langword="true"/> the <c>__iter</c> metamethod will be used instead of <c>next</c>, when available.</param>
		/// <returns></returns>
		public TableEnumerator GetEnumerator(bool allowIterMetamethod = true) {
			return new TableEnumerator(this, allowIterMetamethod);
		}

		IEnumerator<ReadOnlySpan<object?>> IEnumerable<ReadOnlySpan<object?>>.GetEnumerator() => GetEnumerator(true);

		IEnumerator IEnumerable.GetEnumerator() => GetEnumerator(true);

		/// <inheritdoc/>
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
		/// An enumerator-like type which enumerates over a table using its <c>__iter</c> metamethod, or <c>next</c> if no metamethod
		/// is available. The result of this enumerator is the number of Luau values on the stack that are available to be read.
		/// <para/>
		/// Note that this is not like a standard <see cref="IEnumerator"/> because of its interactions with the Luau stack.
		/// <para/>
		/// <strong>Danger:</strong> This enumerator locks the state to prevent unexpected stack changes, and frees the lock
		/// upon disposal. Make sure you dispose of this enumerator!
		/// </summary>
		public sealed class TableIteratorPureLuau : IDisposable {


			/// <summary>
			/// The index used by the public iterator state.
			/// </summary>
			private const int INDEX_PUBLIC_STATE = 1;

			/// <summary>
			/// The index used by the private iterator state.
			/// </summary>
			private const int INDEX_PRIVATE_STATE = 2;

			/// <summary>
			/// Stores the last amount of values that were made present.
			/// </summary>
			private const int INDEX_EXTRA_PUSHED_VALUE_COUNT = 3;

			/// <summary>
			/// The first index used by the values returned from the iterator. Indices beyond this will be used sequentially.
			/// </summary>
			private const int INDEX_VALUES = 4;

			/// <summary>
			/// A reference to the <see cref="LuauState"/> being iterated.
			/// </summary>
			private readonly LuauState _state;

			/// <summary>
			/// A reference to this table.
			/// </summary>
			private readonly LuauTableHandle _table;

			/// <summary>
			/// A reference to the <c>__iter</c> metamethod, if such a thing exists.
			/// </summary>
			private readonly LuauFunctionHandle? __iter;

			/// <summary>
			/// A reference to the actual iterator function that <c>__iter</c> returns.
			/// </summary>
			private LuauFunctionHandle? _iterator;

			/// <summary>
			/// Stores the results of the iterator call in a table so that they do not need to remain on the Luau stack.
			/// </summary>
			private readonly LuauTableHandle _privateValuesStorage;

			internal TableIteratorPureLuau(LuauTableHandle table) {
				ObjectDisposedException.ThrowIf(!table.IsValid, table);

				_table = table;
				_state = table.State;

				_state.IncreaseRefCount();

				_state.EnterLock();
				try {
					_state.NewArray(8);
					_privateValuesStorage = new LuauTableHandle(_state, -1);
					_state.Pop();

					_state.PushTable(table);
					if (_state.GetMetatableField(-1, "__iter")) {
						__iter = _state.ToFunction(-1);
						_state.Pop();
					} else {
						// If there is no iter, write 1 into the number of pushed extra values, because next() always returns two values.
						// Future Xan: This isn't a typo. It's just that because the first value is required for iteration, it isn't counted,
						// it's always there. So we just count the *extra* values.
						_state.PushTable(_privateValuesStorage);
						_state.PushInteger(1);
						_state.RawSetI(-2, INDEX_EXTRA_PUSHED_VALUE_COUNT);
						_state.Pop();
					}
					_state.Pop();

				} finally {
					_state.ExitLock();
				}
			}

			/// <nodoc/>
			~TableIteratorPureLuau() {
				Dispose(false);
			}

			/// <summary>
			/// Should be used after calling <see cref="MoveNext"/> and when that method returns <see langword="true"/>.
			/// <para/>
			/// When called, the most recent iteration's values are pushed to the Luau stack in the same order that they are returned.
			/// That is, the first return value is at <c>-argCount</c> (the <see cref="int"/> returned by this method) and
			/// the last return value is at <c>-1</c>.
			/// </summary>
			/// <returns></returns>
			public int PushCurrent() {
				_state.EnterLock();
				try {
					_state.PushTable(_privateValuesStorage);
					int privateValuesStorage = _state.GetTop();

					_state.RawGetI(privateValuesStorage, INDEX_EXTRA_PUSHED_VALUE_COUNT);
					int extraPushedValueCount = (int)_state.ToInteger(-1);
					_state.Pop(); // Pop integer

					if (extraPushedValueCount == -1) {
						_state.Pop(); // Pop values storage.
						return 0;
					} else {
						_state.RawGetI(privateValuesStorage, INDEX_PUBLIC_STATE);
						for (int i = 0; i < extraPushedValueCount; i++) {
							_state.RawGetI(privateValuesStorage, INDEX_VALUES + i);
						}
						_state.Remove(privateValuesStorage);
						return (int)extraPushedValueCount + 1;
					}
				} finally {
					_state.ExitLock();
				}

			}

			/// <summary>
			/// Move to the next iteration, invoking the iterator function. Returns <see langword="true"/> if the iterator read any data. 
			/// In such a case, <see cref="PushCurrent"/> can be called to push the read values to the Luau stack, where they can be interacted with.
			/// <para/>
			/// Otherwise, this returns <see langword="false"/>, and no data is available. <see cref="PushCurrent"/> should not be used.
			/// </summary>
			/// <returns></returns>
			/// <exception cref="LuauStatusException"></exception>
			public bool MoveNext() {
				_state.EnterLock();
				try {
					_state.PushTable(_privateValuesStorage);
					int privateValuesStorage = _state.GetTop();

					_state.RawGetI(privateValuesStorage, INDEX_EXTRA_PUSHED_VALUE_COUNT);
					int extraPushedValueCount = (int)_state.ToInteger(-1);
					_state.Pop(2); // Pop integer and table.

					if (extraPushedValueCount == -1) {
						// Short circuit exit.
						return false;
					}

					if (__iter != null) {
						// If there is an iter metamethod, the procedure is somewhat more complex.
						string? errorMessage;
						string? debugTrace;
						if (_iterator == null) {
							// We need to initialize the iterator.
							// Call __iter, store _iterator, then set _privateValuesStorage[1] to the public state,
							// set _privateValuesStorage[2] to the private (persistent) state.
							// [3] onward are reserved for the return values of the iterator.
							_state.PushFunction(__iter);
							_state.PushTable(_table);
							LuauStatus initStatus = _state.PCallRich(1, 3, out errorMessage, out debugTrace);
							if (initStatus != LuauStatus.OK) {
								throw new LuauStatusException(initStatus, errorMessage, debugTrace);
							}

							int iterator = _state.AbsoluteIndex(-3);
							int privateState = _state.AbsoluteIndex(-2);
							int initialPublicState = _state.AbsoluteIndex(-1);

							_state.PushTable(_privateValuesStorage);
							privateValuesStorage = _state.GetTop();

							_iterator = _state.ToFunction(iterator)!;
							_state.PushValue(initialPublicState);
							_state.RawSetI(privateValuesStorage, INDEX_PUBLIC_STATE);
							_state.PushValue(privateState);
							_state.RawSetI(privateValuesStorage, INDEX_PRIVATE_STATE);

							_state.Pop(4); // The three return values, and the private values storage table.
						}

						// Now that the iterator is initialized, it can be used.
						_state.PushTable(_privateValuesStorage);
						privateValuesStorage = _state.GetTop();

						_state.PushFunction(_iterator);
						_state.RawGetI(privateValuesStorage, INDEX_PRIVATE_STATE);
						_state.RawGetI(privateValuesStorage, INDEX_PUBLIC_STATE);
						LuauStatus moveNextStatus = _state.PCallRich(2, LuauState.LUA_MULTRET, out errorMessage, out debugTrace);
						if (moveNextStatus != LuauStatus.OK) {
							throw new LuauStatusException(moveNextStatus, errorMessage, debugTrace);
						}
						// Now that it has been called, check the new stack top.
						// privateValuesStorage was the top of the stack before (the function and its arguments are popped once called).
						int pushedValueCount = _state.GetTop() - privateValuesStorage;

						if (_state.TypeOf(privateValuesStorage + 1) is LuauType.Nil or LuauType.None) {
							// None would indicate it being out of the stack range, which would happen if no values were pushed
							_state.PushInteger(-1);
							_state.RawSetI(privateValuesStorage, INDEX_EXTRA_PUSHED_VALUE_COUNT);
							_state.PushNil();
							_state.RawSetI(privateValuesStorage, INDEX_PUBLIC_STATE);
							return false;
						}

						_state.PushInteger(pushedValueCount - 1);
						_state.RawSetI(privateValuesStorage, INDEX_EXTRA_PUSHED_VALUE_COUNT);

						for (int i = 2; i <= pushedValueCount; i++) {
							// We start at 2 because Lua indices start at 1 (not 0), and we want to skip the first.
							int destinationIndex = (INDEX_VALUES + pushedValueCount) - i;
							_state.RawSetI(privateValuesStorage, destinationIndex);
						}

						// Now there is one value left, which is the key. It goes here:
						_state.RawSetI(privateValuesStorage, INDEX_PUBLIC_STATE);

						return true;

					} else {
						// Use next()
						_state.PushTable(_table);
						int table = _state.GetTop();

						_state.PushTable(_privateValuesStorage);
						privateValuesStorage = _state.GetTop();
						_state.RawGetI(privateValuesStorage, INDEX_PUBLIC_STATE);

						if (_state.Next(table)) {
							_state.RawSetI(privateValuesStorage, INDEX_VALUES); // Pops value.
							_state.RawSetI(privateValuesStorage, INDEX_PUBLIC_STATE); // Pops key.
							_state.Pop(); // Pops original table.
							return true;
						} else {
							_state.PushInteger(-1);
							_state.RawSetI(privateValuesStorage, INDEX_EXTRA_PUSHED_VALUE_COUNT);
							_state.Pop(); // Pops original table.
							return false;
						}
					}
				} finally {
					_state.ExitLock();
				}
			}

			/// <inheritdoc/>
			public void Dispose() {
				GC.SuppressFinalize(this);
				Dispose(true);
			}

#pragma warning disable IDE0060
			private void Dispose(bool disposing) {
				__iter?.Dispose();
				_privateValuesStorage.Dispose();
				_state.DecrementRefCount();
			}
#pragma warning restore IDE0060
		}

		/// <summary>
		/// An enumerator-like type which enumerates over a table using its <c>__iter</c> metamethod, or <c>next</c> if no metamethod
		/// is available. The result of this enumerator is the number of Luau values on the stack that are available to be read.
		/// <para/>
		/// <strong>Danger:</strong> This enumerator locks the state to prevent unexpected stack changes, and frees the lock
		/// upon disposal. Make sure you dispose of this enumerator!
		/// </summary>
		public sealed class TableEnumerator : IEnumerator<ReadOnlySpan<object?>> {

			/// <summary>
			/// The span of values that were returned by Luau, parsed into their equivalent C# counterparts.
			/// Note that integers may be represented as <see cref="double"/> because Luau does not have an
			/// integer type.
			/// </summary>
			public ReadOnlySpan<object?> Current => _returnValues.AsSpan()[.._lastReturnValueCount];

			object IEnumerator.Current => ImmutableArray.Create(Current);

			private int _lastReturnValueCount = 0;

			/// <summary>
			/// The index used by the public iterator state.
			/// </summary>
			private const int INDEX_PUBLIC_STATE = 1;

			/// <summary>
			/// The index used by the private iterator state.
			/// </summary>
			private const int INDEX_PRIVATE_STATE = 2;

			/// <summary>
			/// Stores the last amount of values that were made present.
			/// </summary>
			private const int INDEX_EXTRA_PUSHED_VALUE_COUNT = 3;

			/// <summary>
			/// A reference to the <see cref="LuauState"/> being iterated.
			/// </summary>
			private readonly LuauState _state;

			/// <summary>
			/// A reference to this table.
			/// </summary>
			private readonly LuauTableHandle _table;

			/// <summary>
			/// Stores the results of the iterator call in a table so that they do not need to remain on the Luau stack.
			/// </summary>
			private readonly LuauTableHandle _privateValuesStorage;

			/// <summary>
			/// A reference to the <c>__iter</c> metamethod, if such a thing exists.
			/// </summary>
			private readonly LuauFunctionHandle? __iter;

			/// <summary>
			/// A reference to the actual iterator function that <c>__iter</c> returns.
			/// </summary>
			private LuauFunctionHandle? _iterator;

			/// <summary>
			/// This object array stores return values.
			/// </summary>
			private object?[] _returnValues = [];

			internal TableEnumerator(LuauTableHandle table, bool allowIter) {
				ObjectDisposedException.ThrowIf(!table.IsValid, table);

				_table = table;
				_state = table.State;

				_state.IncreaseRefCount();

				_state.EnterLock();
				try {
					_state.NewArray(8);
					_privateValuesStorage = new LuauTableHandle(_state, -1);
					_state.Pop();

					_state.PushTable(table);
					// allowIter MUST be first here
					if (allowIter && _state.GetMetatableField(-1, "__iter")) {
						__iter = _state.ToFunction(-1);
						_state.Pop();
					} else {
						// If there is no iter, write 1 into the number of pushed extra values, because next() always returns two values.
						// Future Xan: This isn't a typo. It's just that because the first value is required for iteration, it isn't counted,
						// it's always there. So we just count the *extra* values.
						_state.PushTable(_privateValuesStorage);
						_state.PushInteger(1);
						_state.RawSetI(-2, INDEX_EXTRA_PUSHED_VALUE_COUNT);
						_state.Pop();
					}
					_state.Pop();

				} finally {
					_state.ExitLock();
				}
			}

			/// <nodoc/>
			~TableEnumerator() {
				Dispose(false);
			}

			/// <summary>
			/// Move to the next iteration, invoking the iterator function. Returns <see langword="true"/> if the iterator read any data. 
			/// In such a case, <see cref="PushToStack(LuauState?)"/> can be called to push the read values to the Luau stack, where they can be interacted with.
			/// <para/>
			/// Otherwise, this returns <see langword="false"/>, and no data is available. <see cref="PushToStack(LuauState?)"/> should not be used.
			/// </summary>
			/// <returns></returns>
			/// <exception cref="LuauStatusException"></exception>
			public bool MoveNext() {
				_state.EnterLock();
				try {
					_state.PushTable(_privateValuesStorage);
					int privateValuesStorage = _state.GetTop();

					_state.RawGetI(privateValuesStorage, INDEX_EXTRA_PUSHED_VALUE_COUNT);
					int extraPushedValueCount = (int)_state.ToInteger(-1);
					_state.Pop(2); // Pop integer and table.

					if (extraPushedValueCount == -1) {
						// Short circuit exit.
						return false;
					}

					if (__iter != null) {
						// If there is an iter metamethod, the procedure is somewhat more complex.
						string? errorMessage;
						string? debugTrace;
						if (_iterator == null) {
							// We need to initialize the iterator.
							// Call __iter, store _iterator, then set _privateValuesStorage[1] to the public state,
							// set _privateValuesStorage[2] to the private (persistent) state.
							// [3] onward are reserved for the return values of the iterator.
							_state.PushFunction(__iter);
							_state.PushTable(_table);
							LuauStatus initStatus = _state.PCallRich(1, 3, out errorMessage, out debugTrace);
							if (initStatus != LuauStatus.OK) {
								throw new LuauStatusException(initStatus, errorMessage, debugTrace);
							}

							int iterator = _state.AbsoluteIndex(-3);
							int privateState = _state.AbsoluteIndex(-2);
							int initialPublicState = _state.AbsoluteIndex(-1);

							_state.PushTable(_privateValuesStorage);
							privateValuesStorage = _state.GetTop();

							_iterator = _state.ToFunction(iterator)!;
							_state.PushValue(initialPublicState);
							_state.RawSetI(privateValuesStorage, INDEX_PUBLIC_STATE);
							_state.PushValue(privateState);
							_state.RawSetI(privateValuesStorage, INDEX_PRIVATE_STATE);

							_state.Pop(4); // The three return values, and the private values storage table.
						}

						// Now that the iterator is initialized, it can be used.
						_state.PushTable(_privateValuesStorage);
						privateValuesStorage = _state.GetTop();

						_state.PushFunction(_iterator);
						_state.RawGetI(privateValuesStorage, INDEX_PRIVATE_STATE);
						_state.RawGetI(privateValuesStorage, INDEX_PUBLIC_STATE);
						LuauStatus moveNextStatus = _state.PCallRich(2, LuauState.LUA_MULTRET, out errorMessage, out debugTrace);
						if (moveNextStatus != LuauStatus.OK) {
							throw new LuauStatusException(moveNextStatus, errorMessage, debugTrace);
						}

						// Now that it has been called, check the new stack top.
						// privateValuesStorage was the top of the stack before (the function and its arguments are popped once called).
						int pushedValueCount = _state.GetTop() - privateValuesStorage;
						if (pushedValueCount > _returnValues.Length) {
							Array.Resize(ref _returnValues, pushedValueCount);
						}

						if (_state.TypeOf(privateValuesStorage + 1) is LuauType.Nil or LuauType.None) {
							// None would indicate it being out of the stack range, which would happen if no values were pushed
							_returnValues = [];
							_lastReturnValueCount = 0;
							_state.PushInteger(-1);
							_state.RawSetI(privateValuesStorage, INDEX_EXTRA_PUSHED_VALUE_COUNT);
							return false;
						}

						_state.PushInteger(pushedValueCount - 1);
						_state.RawSetI(privateValuesStorage, INDEX_EXTRA_PUSHED_VALUE_COUNT);
						_lastReturnValueCount = pushedValueCount;

						for (int i = 1; i <= pushedValueCount; i++) {
							int valueIndex = privateValuesStorage + i;
							_returnValues[i - 1] = _state.ToAny(valueIndex);
						}

						// We need to move the public state value into the storage, so wipe the stack now that everything is copied.
						_state.SetTop(privateValuesStorage + 1);
						_state.RawSetI(privateValuesStorage, INDEX_PUBLIC_STATE); // This will consume the last value.

						return true;

					} else {
						// Use next()
						_state.PushTable(_table);
						int table = _state.GetTop();

						if (_returnValues.Length < 2) {
							Array.Resize(ref _returnValues, 2);
						}

						_state.PushTable(_privateValuesStorage);
						privateValuesStorage = _state.GetTop();
						_state.RawGetI(privateValuesStorage, INDEX_PUBLIC_STATE);

						if (_state.Next(table)) {
							_lastReturnValueCount = 2;
							_returnValues[0] = _state.ToAny(-2);
							_returnValues[1] = _state.ToAny(-1);
							_state.Pop(); // Pops value
							_state.RawSetI(privateValuesStorage, INDEX_PUBLIC_STATE); // Pops key (and uses it).
							_state.Pop(); // Pops original table.
							return true;
						} else {
							_lastReturnValueCount = 0;
							_returnValues = [];
							_state.PushInteger(-1);
							_state.RawSetI(privateValuesStorage, INDEX_EXTRA_PUSHED_VALUE_COUNT);
							_state.Pop(); // Pops original table.
							return false;
						}
					}
				} finally {
					_state.ExitLock();
				}
			}

			/// <inheritdoc/>
			public void Dispose() {
				GC.SuppressFinalize(this);
				Dispose(true);
			}

#pragma warning disable IDE0060
			private void Dispose(bool disposing) {
				__iter?.Dispose();
				_privateValuesStorage.Dispose();
				_state.DecrementRefCount();
			}
#pragma warning restore IDE0060

			/// <inheritdoc/>
			public void Reset() => throw new NotSupportedException();
		}

		/// <summary>
		/// An enumerator which enumerates over the contents of this table.
		/// </summary>
		public struct TableNextEnumerator : IEnumerator<(object key, object? value)> {

			/// <inheritdoc/>
			public readonly (object key, object? value) Current => _current;
			readonly object IEnumerator.Current => _current;

			private (object key, object? value) _current;

			private readonly LuauTableHandle _table;

			private readonly LuauState _state;

			private int _luauRefOfCurrent;

			internal TableNextEnumerator(LuauTableHandle table) {
				_table = table;
				_state = table._state!;
				_state.IncreaseRefCount();
			}

			/// <inheritdoc/>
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
						int keyIdx = _state.AbsoluteIndex(-2);
						int valueIdx = _state.AbsoluteIndex(-1);
						_current = (
							_state.ToAny(keyIdx)!,
							_state.ToAny(valueIdx)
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

			/// <inheritdoc/>
			public void Reset() {
				throw new NotSupportedException();
			}

			/// <inheritdoc/>
			public readonly void Dispose() {
				_state.Unref(_luauRefOfCurrent);
				_state.DecrementRefCount();
			}

		}
	}
}
