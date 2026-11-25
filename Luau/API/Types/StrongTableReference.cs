using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics.X86;
using System.Text;
using System.Xml;

using Luau.API.Access;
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
	/// <strong>Note:</strong> Equality with <see cref="StrongTableReference"/> follows the same rules as it does in Luau, which follows the semantics
	/// of <see cref="LuauState.Equal(int, int)"/> (most notably, the presence of <c>__eq</c> when the tables share a metatable will take precedence,
	/// even if the tables are raw-equal). If a table has been disposed, it is equal to nothing, not even itself, similarly to <see cref="float.NaN"/> 
	/// (with the notable exception of equality with <see langword="null"/> by reference still being correct).
	/// </summary>
	public sealed class StrongTableReference : IDisposable, IEquatable<StrongTableReference>, IEnumerable<ReadOnlySpan<object?>> {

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
		/// Returns <see langword="true"/> if this <see cref="StrongTableReference"/> is valid, which means its state is alive,
		/// and the reference is not nil.
		/// </summary>
		[MemberNotNullWhen(true, nameof(State), nameof(_state))]
		public bool IsValid => _state != null && _state.IsLive && _ref != 0;

		/// <summary>
		/// Returns the address of this table in unmanaged memory.
		/// </summary>
		public size_t Address => _address;

		/// <summary>
		/// Creates a new <see cref="StrongTableReference"/> referencing the provided value at <paramref name="index"/> on the given
		/// <see cref="LuauState"/>'s stack.
		/// </summary>
		/// <param name="state">The state which has the table to store.</param>
		/// <param name="index">The stack index that the table lives on in this state.</param>
		internal unsafe StrongTableReference(LuauState state, int index) {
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
		~StrongTableReference() => Dispose(false);

		/// <summary>
		/// Access this table as you might in Luau. This will use <c>__index</c> and <c>__newindex</c> where applicable.
		/// </summary>
		/// <param name="key"></param>
		/// <returns></returns>
		public object? this[object key] {
			get {
				ObjectDisposedException.ThrowIf(_state == null, this);
				_state.EnterLock();
				int originalTop = _state.GetTop();
				try {
					if (!_state.CheckStack(3)) throw _state.EError("Stack overflow!");

					_state.GetRef(_ref);
					if (key is string stringKey) {
						_state.GetField(-1, stringKey);
					} else {
						_state.Push(key);
						_state.GetTable(-2);
					}
					_state.TryToObject(-1, out object? result);
					return result;
				} finally {
					_state.SetTop(originalTop);
					_state.ExitLock();
				}
			}
			set {
				ObjectDisposedException.ThrowIf(_state == null, this);
				_state.EnterLock();
				int originalTop = _state.GetTop();
				try {
					if (!_state.CheckStack(3)) throw _state.EError("Stack overflow!");

					_state.GetRef(_ref);
					if (key is string stringKey) {
						_state.Push(value);
						_state.SetField(-2, stringKey);
						// integer stuff is only raw.
					} else {
						_state.Push(key);
						_state.Push(value);
						_state.SetTable(-3);
					}
				} finally {
					_state.SetTop(originalTop);
					_state.ExitLock();
				}
			}
		}

		/// <summary>
		/// Similar to <see cref="this[object]"/> but this bypasses the <c>__index</c> metamethod.
		/// </summary>
		/// <param name="key"></param>
		public object? RawGet(object key) {
			ObjectDisposedException.ThrowIf(_state == null, this);
			_state.EnterLock();
			int originalTop = _state.GetTop();
			try {
				if (!_state.CheckStack(3)) throw _state.EError("Stack overflow!");

				_state.GetRef(_ref);
				if (key is string stringKey) {
					_state.RawGetField(-1, stringKey);
				} else if (key is int intKey) {
					_state.RawGetI(-1, intKey);
				} else if (key is long longKey) {
					_state.RawGetI(-1, checked((int)longKey));
				} else {
					_state.Push(key);
					_state.RawGet(-2);
				}
				_state.TryToObject(-1, out object? result);
				return result;
			} finally {
				_state.SetTop(originalTop);
				_state.ExitLock();
			}
		}

		/// <summary>
		/// Similar to <see cref="this[object]"/> but this bypasses the <c>__newindex</c> metamethod.
		/// </summary>
		/// <param name="key"></param>
		/// <param name="value"></param>
		public void RawSet(object key, object? value) {
			ObjectDisposedException.ThrowIf(_state == null, this);
			_state.EnterLock();
			int originalTop = _state.GetTop();
			try {
				if (!_state.CheckStack(3)) throw _state.EError("Stack overflow!");

				_state.GetRef(_ref);
				if (key is string stringKey) {
					_state.Push(value);
					_state.RawSetField(-2, stringKey);
				} else if (key is int intKey) {
					_state.Push(value);
					_state.RawSetI(-2, intKey);
				} else if (key is long longKey) {
					_state.Push(value);
					_state.RawSetI(-2, checked((int)longKey));
				} else {
					_state.Push(key);
					_state.Push(value);
					_state.RawSet(-3);
				}
			} finally {
				_state.SetTop(originalTop);
				_state.ExitLock();
			}
		}

		/// <summary>
		/// Similar to <see cref="this[object]"/> but this bypasses the <c>__index</c> metamethod.
		/// </summary>
		/// <param name="key"></param>
		public T? RawGet<T>(object key) {
			ObjectDisposedException.ThrowIf(_state == null, this);
			_state.EnterLock();
			int originalTop = _state.GetTop();
			try {
				if (!_state.CheckStack(3)) throw _state.EError("Stack overflow!");

				_state.GetRef(_ref);
				if (key is string stringKey) {
					_state.RawGetField(-1, stringKey);
				} else if (key is int intKey) {
					_state.RawGetI(-1, intKey);
				} else if (key is long longKey) {
					_state.RawGetI(-1, checked((int)longKey));
				} else {
					_state.Push(key);
					_state.RawGet(-2);
				}
				_state.TryToObject(-1, out T? result);
				return result;
			} finally {
				_state.SetTop(originalTop);
				_state.ExitLock();
			}
		}

		/// <summary>
		/// Similar to <see cref="this[object]"/> but this bypasses the <c>__newindex</c> metamethod.
		/// </summary>
		/// <param name="key"></param>
		/// <param name="value"></param>
		public void RawSet<T>(object key, T? value) {
			ObjectDisposedException.ThrowIf(_state == null, this);
			_state.EnterLock();
			int originalTop = _state.GetTop();
			try {
				if (!_state.CheckStack(3)) throw _state.EError("Stack overflow!");

				_state.GetRef(_ref);
				if (key is string stringKey) {
					_state.Push(value);
					_state.RawSetField(-2, stringKey);
				} else if (key is int intKey) {
					_state.Push(value);
					_state.RawSetI(-2, intKey);
				} else if (key is long longKey) {
					_state.Push(value);
					_state.RawSetI(-2, checked((int)longKey));
				} else {
					_state.Push(key);
					_state.Push(value);
					_state.RawSet(-3);
				}
			} finally {
				_state.SetTop(originalTop);
				_state.ExitLock();
			}
		}

		/// <summary>
		/// Pushes this <see cref="StrongTableReference"/> onto the stack of the provided <paramref name="state"/>.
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

#if false

		/// <summary>
		/// Attempts to parse this table as a typed array. Returns <see langword="true"/> if successful.
		/// </summary>
		/// <param name="result">The resulting array, or <see langword="null"/> if conversion failed.</param>
		/// <param name="technique">Determines the manner in which the table is enumerated to extract its values.</param>
		/// <param name="flags">Determines how values read from the table are interpreted.</param>
		/// <typeparam name="T"></typeparam>
		public bool TryToArray<T>([NotNullWhen(true)] out T?[]? result, IterationTechnique technique = IterationTechnique.ForInt, IterationFlags flags = IterationFlags.AllowMismatchedReturnValueCount) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			if (!Enum.IsDefined(technique)) throw new InvalidEnumArgumentException(nameof(technique), (int)technique, typeof(IterationTechnique));

			_state.EnterLock();
			try {
				bool interpretMismatchesAsDefault = flags.HasFlag(IterationFlags.MismatchedTypesReadAsDefault);
				if (technique == IterationTechnique.ForInt) {
					bool rawlen = flags.HasFlag(IterationFlags.Rawlen);
					bool rawget = flags.HasFlag(IterationFlags.Rawget);

					_state.GetRef(_ref);
					int length = rawlen ? _state.ObjLen(-1) : _state.ObjLenOverridable(-1);
					if (length == 0) {
						result = [];
						return true;
					}

					result = new T[length];
					for (int i = 0; i < result.Length; i++) {
						if (rawget) {
							_state.RawGetI(-1, i + 1);
						} else {
							_state.PushInteger(i + 1);
							_state.GetTable(-2);
						}
						if (!_state.TryToObject(-1, out T? toStore).HasValue) {
							if (!interpretMismatchesAsDefault) {
								result = default;
								return false;
							}
						}
						result[i] = toStore;
					}
					return true;
				} else {
					bool rawAccess = technique == IterationTechnique.Next;
					using LuauIterator iterator = new LuauIterator(this, rawAccess);
					List<T?> resultEarly = [];
					bool isTupleType = ValueTupleAccessor.IsValueTupleType(typeof(T));
					bool allowMismatchSize = flags.HasFlag(IterationFlags.AllowMismatchedReturnValueCount);
					int tupleSize = ValueTupleAccessor.GetValueTupleSize(typeof(T));
					while (iterator.MoveNext()) {
						int valueCount = iterator.PushCurrent();

#error *pretty sure* this is wrong because next() returns the ordinal in the first slot, and the value in the second slot. And __iter is the wild west.
						if (isTupleType) {
							if (tupleSize != valueCount && !allowMismatchSize) {
								_state.Pop(valueCount);
								result = null;
								return false;
							}

							bool couldReadAllValuesStrictly = _state.TryToManyObjects(-valueCount, out T tuple, !interpretMismatchesAsDefault);
							_state.Pop(valueCount);
							if (!couldReadAllValuesStrictly) {
								// This condition will never be met if interpretMismatchesAsDefault = true
								result = null;
								return false;
							}
							resultEarly.Add(tuple);
						} else {
							if (valueCount != 1 && !allowMismatchSize) {
								_state.Pop(valueCount);
								result = null;
								return false;
							}

							bool typeMatches = _state.TryToObject(-valueCount, out T? value).HasValue;
							_state.Pop(valueCount);
							if (!typeMatches) {
								if (!interpretMismatchesAsDefault) {
									result = null;
									return false;
								}
							}
							resultEarly.Add(value);
						}
					}
					result = resultEarly.ToArray();
					return true;
				}
			} finally {
				_state.ExitLock();
			}
		}

#endif

		/// <summary>
		/// This is an alternative to <see cref="GetEnumerator(bool)"/>. In this iterator, the result values may be pushed onto the
		/// Luau stack for interaction after calling <see cref="LuauIterator.MoveNext"/> via the <see cref="LuauIterator.PushCurrent"/> method.
		/// </summary>
		/// <returns></returns>
		public LuauIterator GetPureLuauIterator() {
			return new LuauIterator(this);
		}

		/// <summary>
		/// Returns a <see cref="LuauEnumerator"/> which can be used to iterate over this table like <c>next</c> does in Lua.
		/// When possible and desired, this is even capable of using the custom <c>__iter</c> metamethod on user-defined tables.
		/// <para/>
		/// Note that this method can be somewhat slow due to conversion overhead from Luau to C#.
		/// </summary>
		/// <param name="rawAccess">If <see langword="true"/> the <c>next()</c> function will always be used, even if the table declares an <c>__iter</c> metamethod.</param>
		/// <returns></returns>
		public LuauEnumerator GetEnumerator(bool rawAccess = false) {
			return new LuauEnumerator(this, rawAccess);
		}

		IEnumerator<ReadOnlySpan<object?>> IEnumerable<ReadOnlySpan<object?>>.GetEnumerator() => GetEnumerator();

		IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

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
		public override bool Equals(object? obj) => Equals(obj as StrongTableReference);

		/// <inheritdoc/>
		public override int GetHashCode() => _hash;

		/// <summary>
		/// Outputs the address of this table, like <c>table @ 0x0123456789ABCDEF</c>
		/// </summary>
		/// <returns></returns>
		public override string ToString() => _name;

		/// <summary>
		/// Compares this table to the provided <paramref name="other"/> table using <see cref="LuauState.Equal(int, int)"/>.
		/// This will invoke the <c>__eq</c> metamethod if both tables share the same metatable.
		/// </summary>
		/// <param name="other"></param>
		/// <returns></returns>
		public bool Equals(StrongTableReference? other) {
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
		public bool RawEquals(StrongTableReference? other) {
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
		public static bool operator ==(StrongTableReference? left, StrongTableReference? right) {
			if (left is null && right is null) return true;
			if (left is null || right is null) return false;
			return left.Equals(right);
		}

		/// <nodoc/>
		public static bool operator !=(StrongTableReference? left, StrongTableReference? right) => !(left == right);

		/// <summary>
		/// Used to determine how to iterate this table.
		/// </summary>
		public enum IterationTechnique {

			/// <summary>
			/// Represents a standard for loop with an incrementing number; <c><see langword="for"/> i = 1, #t <see langword="do"/></c>
			/// </summary>
			ForInt,

			/// <summary>
			/// Represents a for loop using the <c>next()</c> function.
			/// <para/>
			/// Note that when converting to an array, the keys are ignored entirely and the values are packed in sequence.
			/// </summary>
			Next,

			/// <summary>
			/// Represents a for loop using the <c>__iter</c> metamethod. If the metamethod is not available, this falls back to <see cref="Next"/>.
			/// <para/>
			/// Note that when converting to an array, the keys are ignored entirely and the values are packed in sequence.
			/// </summary>
			IterMetamethod

		}

		/// <summary>
		/// Flags which modify the rules of conversion.
		/// </summary>
		public enum IterationFlags { 

			/// <summary>
			/// No unique flags.
			/// </summary>
			None,

			/// <summary>
			/// Only works with <see cref="IterationTechnique.ForInt"/>; this changes the loop such that the length of the table
			/// is acquired via <c><see langword="rawlen"/>(t)</c> rather than <c>#t</c>, bypassing the <c>__len</c> metamethod.
			/// </summary>
			Rawlen = 1 << 0,

			/// <summary>
			/// Only works with <see cref="IterationTechnique.ForInt"/>; this changes the loop such that the value in the table is
			/// indexed as <c><see langword="rawget"/>(t, i)</c> instead of <c>t[i]</c>, bypassing the <c>__index</c> metamethod.
			/// </summary>
			Rawget = 1 << 1,

			/// <summary>
			/// Only works with <see cref="IterationTechnique.IterMetamethod"/>; if the iterator returns more or less than than the 
			/// number of values that are available in the return type (i.e. the return type is a single value and the iterator returns
			/// more than one value, or the return type is a <see cref="ValueTuple"/>-type but the iterator returns the wrong amount of
			/// values), this will trim out any extra values, or substitute any missing values with <see langword="default"/>. Otherwise,
			/// it will count as a failure.
			/// </summary>
			AllowMismatchedReturnValueCount = 1 << 2,

			/// <summary>
			/// If the iterator or table indexer returns a type that is not convertable to the desired table type, it will be stored
			/// as <see langword="default"/>. Otherwise, it will count as a failure.
			/// </summary>
			MismatchedTypesReadAsDefault = 1 << 3

		}

	}
}
