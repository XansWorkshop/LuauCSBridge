using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Text;

using Luau.Native;

namespace Luau.API.Types {
	/// <summary>
	/// A highly advanced  enumerator-like type which iterates over a table using its <c>__iter</c> metamethod, or <c>next()</c> if no metamethod
	/// is available. The result of this enumerator is a span over the objects that were returned by the iterator function, typically
	/// two values, but Lua has no defined amount and so any number of values other than zero are allowed. The first value is never
	/// <c>nil</c> (because that terminates the iterator instead of being returned).
	/// <para/>
	/// Not to be confused with <see cref="LuauIterator"/>, a similar type optimized for iterating a table as part of a Luau C function.
	/// <para/>
	/// <strong>Danger:</strong> This enumerator locks the state to prevent unexpected stack changes, and frees the lock
	/// upon disposal. Make sure you dispose of this enumerator!
	/// <para/>
	/// <strong>Differences between <see cref="LuauIterator"/> and <see cref="LuauEnumerator"/>:</strong> These two types do the same thing:
	/// They iterate over a table or userdata using <c>__iter</c> when available or <c>next()</c> otherwise. The difference between these two
	/// is that <see cref="LuauIterator"/> <em>remains purely in Luau</em>. It is best suited for when you plan to iterate over a table or
	/// userdata as part of some Luau function implementation, as it allows pushing the iterated values onto the Luau stack for use directly.
	/// In contrast, <see cref="LuauEnumerator"/> <em>exposes its values to C#</em>. It is best suited for when you plan to use the values
	/// in C# itself, effectively reading the table from C#. It is <em>slightly</em> slower as it must perform conversion of all stack values,
	/// but permits full use of Luau iterators from C#.
	/// </summary>
	public sealed class LuauEnumerator : IEnumerator<ReadOnlySpan<object?>> {

		/// <summary>
		/// The span of values that were returned by Luau, parsed into their equivalent C# counterparts.
		/// Note that integers may be represented as <see cref="double"/> because Luau does not have an
		/// integer type.
		/// </summary>
		public ReadOnlySpan<object?> Current => _returnValues != null ? _returnValues.AsSpan()[.._lastReturnValueCount] : default;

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
		/// A reference to this table, stored as a Luau ref number.
		/// </summary>
		private readonly int _objectRef;

		/// <summary>
		/// Stores the results of the iterator call in a table so that they do not need to remain on the Luau stack.
		/// </summary>
		private readonly StrongTableReference _privateValuesStorage;

		/// <summary>
		/// A reference to the <c>__iter</c> metamethod, if such a thing exists.
		/// </summary>
		private readonly StrongFunctionReference? __iter;

		/// <summary>
		/// A reference to the actual iterator function that <c>__iter</c> returns.
		/// </summary>
		private StrongFunctionReference? _iterator;

		/// <summary>
		/// This object array stores return values.
		/// </summary>
		private object?[] _returnValues = [];


		/// <summary>
		/// Nasty. Abhorrent.
		/// </summary>
		/// <param name="table"></param>
		/// <param name="index"></param>
		/// <returns></returns>
		private static LuauState ExtractTableHelper(StrongTableReference table, out int index) {
			ObjectDisposedException.ThrowIf(!table.IsValid, table);
			table.PushToStack();
			index = table.State!.GetTop();
			return table.State!;
		}

		/// <summary>
		/// Create a new <see cref="LuauIterator"/> which iterates over the <see cref="StrongTableReference"/>.
		/// <para/>
		/// Once acquired, the object is stored internally, so it can be popped off of the stack or moved without consequence. 
		/// The reference can also be disposed of safely.
		/// </summary>
		/// <param name="table">The table to iterate over.</param>
		/// <param name="rawAccess">If <see langword="true"/>, <c>next()</c> is always used even if the table declares the <c>__iter</c> metamethod.</param>
		public LuauEnumerator(StrongTableReference table, bool rawAccess = false) : this(ExtractTableHelper(table, out int index), index, rawAccess) {
			table.State!.Pop(); // Get rid of the pushed value from ExtractTableHelper
		}

		/// <summary>
		/// Create a new <see cref="LuauIterator"/> which iterates over the <c>table</c> or <c>userdata</c> at the provided <paramref name="index"/>
		/// on the given <paramref name="state"/>'s stack.
		/// </summary>
		/// <param name="state">The <see cref="LuauState"/> to find the <c>table</c> or <c>userdata</c> from.</param>
		/// <param name="index">The index of the <c>table</c> or <c>userdata</c> on the stack.</param>
		/// <param name="rawAccess">If <see langword="true"/>, <c>next()</c> is always used even if the table declares the <c>__iter</c> metamethod. This will fail on userdatas, because they cannot be iterated by <c>next()</c></param>
		public LuauEnumerator(LuauState state, int index, bool rawAccess = false) {
			_state = state;
			_state.IncreaseRefCount();

			_state.EnterLock();
			try {
				if (!_state.CheckStack(3)) throw _state.EError("Stack overflow! Unable to allocate the space on the stack to prep the iterator.");

				_state.PushValue(index);
				_objectRef = state.Ref();

				_state.NewArray(4);
				_privateValuesStorage = new StrongTableReference(_state, -1);
				_state.Pop();

				_state.GetRef(_objectRef);
				// allowIter MUST be first here
				if (!rawAccess && _state.GetMetatableField(-1, "__iter")) {
					__iter = _state.ToFunction(-1);
					_state.Pop();
				} else {
					if (_state.IsUserdata(-1)) {
						_state.Pop();
						_state.Unref(_objectRef);
						_state.DecrementRefCount();
						if (rawAccess) {
							throw new NotSupportedException("Cannot use next() on a userdata.");
						} else {
							throw new NotSupportedException("Userdata does not provide an __iter metamethod and thus it cannot be enumerated.");
						}
					} else if (!_state.IsTable(-1)) {
						_state.Pop();
						_state.Unref(_objectRef);
						_state.DecrementRefCount();
						throw new NotSupportedException("The provided value on the stack is not a table or userdata.");
					}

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
		~LuauEnumerator() {
			Dispose(false);
		}

		/// <summary>
		/// Move to the next iteration, invoking the iterator function. Returns <see langword="true"/> if the iterator read any data. 
		/// In such a case, <see cref="Current"/> is updated to contain all values that the iterator pushed to the Luau stack in this iteration.
		/// <para/>
		/// Otherwise, this returns <see langword="false"/>, and no data is available.
		/// </summary>
		/// <returns></returns>
		/// <exception cref="LuauStatusException"></exception>
		public bool MoveNext() {
			_state.EnterLock();
			try {
				if (!_state.CheckStack(6)) throw _state.EError("Stack overflow! Unable to allocate the space on the stack to invoke the iterator.");

				_state.PushTable(_privateValuesStorage);
				int privateValuesStorage = _state.GetTop();

				_state.RawGetI(privateValuesStorage, INDEX_EXTRA_PUSHED_VALUE_COUNT);
				int extraPushedValueCount = (int)_state.ToIntegerExplicit(-1);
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
						_state.PushFunctionRef(__iter);
						_state.GetRef(_objectRef);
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

					_state.PushFunctionRef(_iterator);
					_state.RawGetI(privateValuesStorage, INDEX_PRIVATE_STATE);
					_state.RawGetI(privateValuesStorage, INDEX_PUBLIC_STATE);
					LuauStatus moveNextStatus = _state.PCallRich(2, LuauState.LUA_MULTRET, out errorMessage, out debugTrace);
					if (moveNextStatus != LuauStatus.OK) {
						throw new LuauStatusException(moveNextStatus, errorMessage, debugTrace);
					}
					if (!_state.CheckStack(2)) throw _state.EError("Stack overflow! Unable to allocate the space on the stack to return the values from the iterator.");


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
						_state.TryToObject(valueIndex, out _returnValues[i - 1]);
					}

					// We need to move the public state value into the storage, so wipe the stack now that everything is copied.
					_state.SetTop(privateValuesStorage + 1);
					_state.RawSetI(privateValuesStorage, INDEX_PUBLIC_STATE); // This will consume the last value.

					return true;

				} else {
					// Use next()
					if (!_state.CheckStack(3)) throw _state.EError("Stack overflow! Unable to allocate the space on the stack to call next().");

					_state.GetRef(_objectRef);
					int table = _state.GetTop();

					if (_returnValues.Length < 2) {
						Array.Resize(ref _returnValues, 2);
					}

					_state.PushTable(_privateValuesStorage);
					privateValuesStorage = _state.GetTop();
					_state.RawGetI(privateValuesStorage, INDEX_PUBLIC_STATE);

					if (_state.Next(table)) {
						_lastReturnValueCount = 2;
						_state.TryToObject(-2, out _returnValues[0]);
						_state.TryToObject(-1, out _returnValues[1]);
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
			_returnValues = null!;
		}
#pragma warning restore IDE0060

		/// <inheritdoc/>
		public void Reset() => throw new NotSupportedException();
	}
}
