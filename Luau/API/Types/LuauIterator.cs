using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

using Luau.API.Access;
using Luau.Native;

namespace Luau.API.Types {

	/// <summary>
	/// A highly advanced iterator around Luau objects. On tables and userdatas, this will attempt to use the <c>__iter</c> metamethod,
	/// falling back to the built-in <c>next()</c> function for tables. This pushes the values to the Luau stack when desired, allowing
	/// them to be used in a very convenient and standardized way, a bit like a "smart <see cref="LuauState.Next"/>".
	/// <para/>
	/// Not to be confused with <see cref="LuauEnumerator"/>, a similar type optimized for reading Luau tables/userdatas into C#.
	/// <para/>
	/// To operate, it follows an enumerator-like pattern wherein there is a <see cref="MoveNext"/> function. However, to actually
	/// use the data, you must call <see cref="PushCurrent"/> which will push the values onto the <see cref="LuauState"/>'s stack
	/// and return the number of values that were made available.
	/// <para/>
	/// <strong>Danger:</strong> This enumerator locks the state to prevent unexpected stack changes from other threads, and frees 
	/// the lock upon disposal. Make sure you dispose of this enumerator!
	/// <para/>
	/// <strong>Differences between <see cref="LuauIterator"/> and <see cref="LuauEnumerator"/>:</strong> These two types do the same thing:
	/// They iterate over a table or userdata using <c>__iter</c> when available or <c>next()</c> otherwise. The difference between these two
	/// is that <see cref="LuauIterator"/> <em>remains purely in Luau</em>. It is best suited for when you plan to iterate over a table or
	/// userdata as part of some Luau function implementation, as it allows pushing the iterated values onto the Luau stack for use directly.
	/// In contrast, <see cref="LuauEnumerator"/> <em>exposes its values to C#</em>. It is best suited for when you plan to use the values
	/// in C# itself, effectively reading the table from C#. It is <em>slightly</em> slower as it must perform conversion of all stack values,
	/// but permits full use of Luau iterators from C#.
	/// </summary>
	public sealed class LuauIterator : IDisposable {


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
		/// A reference to the <c>__iter</c> metamethod, if such a thing exists.
		/// </summary>
		private readonly StrongFunctionReference? __iter;

		/// <summary>
		/// A reference to the actual iterator function that <c>__iter</c> returns.
		/// </summary>
		private StrongFunctionReference? _iterator;

		/// <summary>
		/// Stores the results of the iterator call in a table so that they do not need to remain on the Luau stack.
		/// </summary>
		private readonly StrongTableReference _privateValuesStorage;

		/// <summary>
		/// The reference to the table/userdata that this was initialized with. Use with <see cref="LuauState.GetRef"/>
		/// </summary>
		private readonly int _objectRef;

		/// <summary>
		/// If true, the <c>__iter</c> metamethod is in use. Otherwise, <c>next()</c> is in use.
		/// </summary>
		public bool IsUsingIter => _iterator != null;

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
		/// <param name="rawAccess">If <see langword="true"/>, <c>next()</c> is always used even if the table declares the <c>__iter</c> metamethod. This will fail on userdatas, because they cannot be iterated by <c>next()</c></param>
		public LuauIterator(StrongTableReference table, bool rawAccess = false) : this(ExtractTableHelper(table, out int index), index, rawAccess) {
			table.State!.Pop(); // Get rid of the pushed value from ExtractTableHelper
		}

		/// <summary>
		/// Create a new <see cref="LuauIterator"/> which iterates over the object at the provided <paramref name="index"/> on the
		/// Luau stack of <paramref name="state"/>.
		/// <para/>
		/// Once acquired, the object is stored internally, so it can be popped off of the stack or moved without consequence.
		/// </summary>
		/// <param name="state">The state that the target object lives on.</param>
		/// <param name="index">The index of the object in the state's stack.</param>
		/// <param name="rawAccess">If <see langword="true"/>, <c>next()</c> is always used even if the table declares the <c>__iter</c> metamethod. This will fail on userdatas, because they cannot be iterated by <c>next()</c></param>
		/// <exception cref="NotSupportedException">The object has no <c>__iter</c> metamethod, and <c>next()</c> cannot be used because it's not a table.</exception>
		public LuauIterator(LuauState state, int index, bool rawAccess = false) {
			_state = state;
			_state.IncreaseRefCount();

			_state.EnterLock();
			try {
				if (!_state.CheckStack(3)) throw _state.EError("Stack overflow! Unable to allocate the space on the stack to prep the iterator.");

				_state.PushValue(index);
				_objectRef = state.Ref();

				_state.NewArray(8);
				_privateValuesStorage = new StrongTableReference(_state, -1);
				_state.Pop();

				_state.PushValue(index);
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
					// Future Xan: This isn't a typo (if you were expecting "2"). It's just that because the first value is required for iteration,
					// it isn't counted, it's always there. So we just count the *extra* values, of which there are 1 in next().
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
		~LuauIterator() {
			Dispose(false);
		}

		/// <summary>
		/// A special helper method which enumerates over every field of an enum:
		/// <para/>
		/// <c>for ordinal, name, value in SomeEnumType do ... end</c>
		/// </summary>
		/// <param name="state"></param>
		/// <param name="enumType"></param>
		/// <returns></returns>
		public static int PushIteratorOverEnumMembers(LuauState state, Type enumType) {
			return PushIteratorToLuauStack(state, EnumerateEnumValues(enumType));
		}

		private static IEnumerable<(string, object)> EnumerateEnumValues(Type enumType) {
			string[] names = Enum.GetNames(enumType);
			Array values = Enum.GetValues(enumType);
			for (int i = 0; i < names.Length; i++) {
				yield return (names[i], values.GetValue(i)!);
			}
		}

		/// <summary>
		/// A helper method which pushes the return values for an iterator. This could be the <c>__iter</c> metamethod of a type,
		/// or a custom declared iterator function. Either way, it is valid. In particular, this wraps an <see cref="IEnumerable"/>
		/// and gets its <see cref="IEnumerator"/>.
		/// <para/>
		/// This method always returns <c>3</c>, since that's how many values are pushed to the stack, that way this can be used
		/// after a <see langword="return"/> statement.
		/// </summary>
		/// <param name="state"></param>
		/// <param name="enumerable">The enumerable which will be represented.</param>
		/// <returns></returns>
		public static unsafe int PushIteratorToLuauStack(LuauState state, IEnumerable enumerable) {
			/*	FUTURE XAN: A CRASH COURSE ON ITERATORS
			
				An Iterator function (pairs, ipairs, __iter and etc.) returns three values when called:
					1. Iteration Function
					2. Private State
					3. Initial Public State
	
					1. Iteration Function
						THIS FUNCTION ACCEPTS TWO PARAMETERS ONLY: Private State, Public State
		
						This function returns *n* values. These values are the ones that come after the "for" in Lua, so it can be any amount.
							for p1, p2, ..., pn in MyCustomIterator(...) do

						It is called on every iteration.

						NOTICE:	While the iterator can return multiple values, the first one is reserved and MUST be the public state! 
						WHY:	This value is "passed back". That is, the next iteration will have its Public State parameter set to the value 
								which was was returned by the last call to the Iterator Function
		
						If the public state is returned as nil, it terminates the iterator. This is how you instruct Lua to stop the loop.
		
					2. Private State
						This value is passed into the Private State argument of the Iteration Function every time it gets called. 
						It can be anything, even nil, and is the same reference every time. This means you can't edit it, unless it's a table and
						you edit the table's contents.

						This exists as an optimization to avoid using upvalues in the iterator function.
		
					3. Initial Public State
						This is a variable that gets returned by and passed back into the Iteration Function.

			 */

			state.EnterLock();
			try {
				if (!state.CheckStack(2)) throw state.EError("Stack overflow! Unable to allocate the space on the stack to push the iterator.");

				// Push callback:
				state.PushCFunctionPtr(&LuauIteratorMoveNext, "__iter::MoveNext", 0);

				// Push userdata:
				GCHandle handle = GCHandle.Alloc(enumerable.GetEnumerator());
				ssize_t* storage = state.NewUserdataWithDestructor<ssize_t>(&LuauIteratorDispose);
				*storage = GCHandle.ToIntPtr(handle);

				// Push accumulator.
				state.PushInteger(0);
				return 3;
			} finally {
				state.ExitLock();
			}
		}


		/// <summary>
		/// A helper method which pushes the return values for an iterator. This could be the <c>__iter</c> metamethod of a type,
		/// or a custom declared iterator function. Either way, it is valid. In particular, this wraps an existing <see cref="IEnumerator"/>.
		/// <para/>
		/// This method always returns <c>3</c>, since that's how many values are pushed to the stack, that way this can be used
		/// after a <see langword="return"/> statement.
		/// </summary>
		/// <param name="state"></param>
		/// <param name="enumerator">The enumerator which will be represented.</param>
		/// <returns></returns>
		public static unsafe int PushIteratorToLuauStack(LuauState state, IEnumerator enumerator) {
			state.EnterLock();
			try {
				if (!state.CheckStack(2)) throw state.EError("Stack overflow! Unable to allocate the space on the stack to push the iterator.");

				// Push callback:
				state.PushCFunctionPtr(&LuauIteratorMoveNext, "__iter::MoveNext", 0);

				// Push userdata:
				GCHandle handle = GCHandle.Alloc(enumerator);
				ssize_t* storage = state.NewUserdataWithDestructor<ssize_t>(&LuauIteratorDispose);
				*storage = GCHandle.ToIntPtr(handle);

				// Push accumulator.
				state.PushInteger(0);
				return 3;
			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static unsafe int LuauIteratorMoveNext(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				ssize_t* gcHandleValue = (ssize_t*)state.ToUserdata(1);
				if (*gcHandleValue == 0) return 0; // Return no value, this has the same effect.

				long accumulator = state.ToIntegerExplicit(2);
				GCHandle handle = GCHandle.FromIntPtr(*gcHandleValue);
				IEnumerator enumerator = (IEnumerator)handle.Target!;

				if (enumerator.MoveNext()) {

					object? current = enumerator.Current;
					if (current != null && ValueTupleAccessor.IsValueTupleType(current.GetType())) {
						object?[] values = ValueTupleAccessor.GetTupleValues((ITuple)current).ToArray();
						if (!state.CheckStack(values.Length + 1)) {
							return state.Error($"Stack overflow during enumeration! Too many values to push to the stack for this iteration (tuple of size {values.Length} could not fit onto the stack)");
						}

						state.PushInteger(accumulator + 1);
						foreach (object? value in values) {
							state.Push(value);
						}
						return values.Length + 1;
					} else {
						state.PushInteger(accumulator + 1);
						state.Push(current);
						return 2;
					}
				} else {
					handle.Free(); // No need to keep a completed enumerator alive.
					*gcHandleValue = 0; // Also make the handle number null.

					// It may be disposable if it's IEnumerator<T> (which it probably is, frankly).
					if (enumerator is IDisposable disposable) {
						disposable.Dispose();
					}
					return 0; // Return no value, this has the same effect.
				}

			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static unsafe void LuauIteratorDispose(lua_State* L, void* userdata) {
			ssize_t* valueAtUserdata = (ssize_t*)userdata;
			GCHandle handle = GCHandle.FromIntPtr(*valueAtUserdata);
			if (handle.IsAllocated) handle.Free();
		}

		/// <summary>
		/// Should be used after calling <see cref="MoveNext"/> and when that method returns <see langword="true"/>.
		/// This method returns the number of values that got pushed to the Luau stack. Remember to use <see cref="LuauState.Pop"/>
		/// after this to remove them from the stack once you are done.
		/// <para/>
		/// When called, the most recent iteration's values are pushed to the Luau stack in the same order that they are returned.
		/// That is, the first return value is at <c>-argCount</c> (the negative of the <see cref="int"/> returned by this method) and
		/// the last return value is at <c>-1</c>.
		/// <para/>
		/// The return value of this method is always nonzero and positive, unless iteration has terminated (i.e. <see cref="MoveNext"/>
		/// returned <see langword="false"/>).
		/// </summary>
		/// <returns></returns>
		public int PushCurrent() {
			_state.EnterLock();
			try {
				if (!_state.CheckStack(2)) throw _state.EError("Stack overflow! Unable to push values needed to read the number of current values to push.");

				_state.PushTable(_privateValuesStorage);
				int privateValuesStorage = _state.GetTop();

				_state.RawGetI(privateValuesStorage, INDEX_EXTRA_PUSHED_VALUE_COUNT);
				int extraPushedValueCount = (int)_state.ToIntegerExplicit(-1);
				_state.Pop(); // Pop integer

				if (extraPushedValueCount == -1) {
					_state.Pop(); // Pop values storage.
					return 0;
				} else {
					if (!_state.CheckStack(extraPushedValueCount)) throw _state.EError("Stack overflow! Unable to allocate space needed to push all return values.");

					_state.RawGetI(privateValuesStorage, INDEX_PUBLIC_STATE);
					for (int i = 0; i < extraPushedValueCount; i++) {
						_state.RawGetI(privateValuesStorage, INDEX_VALUES + i);
					}
					_state.Remove(privateValuesStorage);
					return extraPushedValueCount + 1;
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
				if (!_state.CheckStack(3)) throw _state.EError("Stack overflow! Unable to push values to invoke the iterator.");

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
					_state.GetRef(_objectRef);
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
}
