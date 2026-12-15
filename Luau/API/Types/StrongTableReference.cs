using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.X86;
using System.Text;
using System.Xml;

using Luau.API.Access;
using Luau.Native;

namespace Luau.API.Types {

	/// <summary>
	/// Represents a Luau table. This table can be enumerated over or iterated over to access its values from C#, as well as modified
	/// from C#.
	/// <para/>
	/// Disposing of this instance will free the reference to the table and to the <see cref="LuauState"/>. If this was the last thing
	/// keeping the <see cref="LuauState"/> alive, it may allow the state to be closed.
	/// <para/>
	/// This provides some operator overloads. These overloads make use of metamethods when applicable, for instance 
	/// <see cref="Equals(StrongTableReference?)"/> will call the <c>__eq</c> metamethod in the same circumstances that Luau would use it.
	/// The <c>__lt</c> and <c>__le</c> metamethods are also supported. Arithmetic overloads are not supported, however.
	/// </summary>
	public sealed class StrongTableReference : IDisposable, IEquatable<StrongTableReference>, IComparable<StrongTableReference>, IEnumerable<ReadOnlySpan<object?>> {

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
					if (!state.CheckStack(1)) throw state.EError("Stack overflow! Unable to allocate the stack space to load the table.");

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

		/// <summary>
		/// Creates a new table. This table is stored in the <see cref="LuauState.GlobalState"/>.
		/// </summary>
		/// <returns></returns>
		public static StrongTableReference CreateTable<T>(IEnumerable<T> values) {
			LuauState state = LuauState.GlobalState;
			state.EnterLock();
			try {
				if (!state.CheckStack(2)) throw state.EError("Stack overflow! Unable to allocate the space on the stack to write to a new table.");

				_ = values.TryGetNonEnumeratedCount(out int count);
				state.NewArray(count);
				int index = 1;
				foreach (T value in values) {
					state.Push(value);
					state.RawSetI(-2, checked(index++));
				}
				StrongTableReference result = new StrongTableReference(state, -1);
				state.Pop(); // Rid of the table now that it's cached.
				return result;

			} finally {
				state.ExitLock();
			}
		}

		/// <summary>
		/// Creates a new table. This table is stored in the <see cref="LuauState.GlobalState"/>.
		/// </summary>
		/// <returns></returns>
		public static StrongTableReference CreateTable(IEnumerable values) {
			LuauState state = LuauState.GlobalState;
			state.EnterLock();
			try {
				if (!state.CheckStack(2)) throw state.EError("Stack overflow! Unable to allocate the space on the stack to write to a new table.");

				state.NewTable();
				int index = 1;
				foreach (object? value in values) {
					state.Push(value);
					state.RawSetI(-2, checked(index++));
				}
				StrongTableReference result = new StrongTableReference(state, -1);
				state.Pop(); // Rid of the table now that it's cached.
				return result;

			} finally {
				state.ExitLock();
			}
		}

		/// <summary>
		/// Creates a new empty table. This table is stored in the <see cref="LuauState.GlobalState"/>.
		/// </summary>
		/// <returns></returns>
		public static StrongTableReference CreateTable() {
			LuauState state = LuauState.GlobalState;
			state.EnterLock();
			try {
				if (!state.CheckStack(1)) throw state.EError("Stack overflow! Unable to allocate the space on the stack to write to a new table.");

				state.NewTable();
				StrongTableReference result = new StrongTableReference(state, -1);
				state.Pop(); // Rid of the table now that it's cached.
				return result;

			} finally {
				state.ExitLock();
			}
		}

		/// <nodoc/>
		~StrongTableReference() => Dispose(false);

		/// <summary>
		/// <strong>Danger:</strong> This uses Luau's indexing semantics; <em>1</em> is the first index, <em>not 0!</em>
		/// <para/>
		/// Access this table as you might in Luau. This will use <c>__index</c> and <c>__newindex</c> where applicable.
		/// <para/>
		/// It is valid to set <see langword="null"/> - this will remove the value from the table.
		/// </summary>
		/// <param name="key">The object to index the table with. Can be any Luau-compatible object, but <see cref="string"/> and <see cref="int"/> are the best options.</param>
		/// <returns></returns>
		/// <exception cref="InvalidOperationException">The table is read-only.</exception>
		/// <exception cref="SEHException">An error occurs within the Luau VM.</exception>
		public object? this[object key] {
			get {
				ObjectDisposedException.ThrowIf(_state == null, this);
				_state.EnterLock();
				int originalTop = _state.GetTop();
				try {
					if (!_state.CheckStack(3)) throw _state.EError("Stack overflow! Unable to load the values needed to read from the table.");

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
					if (!_state.CheckStack(3)) throw _state.EError("Stack overflow! Unable to load the values needed to write to the table.");

					_state.GetRef(_ref);
					if (_state.GetTableReadOnly(-1)) {
						_state.Pop();
						throw new InvalidOperationException("This table is read-only.");
					}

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
		/// <param name="key">The object to index the table with. Can be any Luau-compatible object, but <see cref="string"/> and <see cref="int"/> are the best options.</param>
		/// <exception cref="SEHException">An error occurs within the Luau VM.</exception>
		public object? RawGet(object key) {
			ObjectDisposedException.ThrowIf(_state == null, this);
			_state.EnterLock();
			int originalTop = _state.GetTop();
			try {
				if (!_state.CheckStack(3)) throw _state.EError("Stack overflow! Unable to load the values needed to read from the table.");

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
		/// <param name="key">The object to index the table with. Can be any Luau-compatible object, but <see cref="string"/> and <see cref="int"/> are the best options.</param>
		/// <param name="value">The value to assign, or <see langword="null"/> to erase the value.</param>
		/// <exception cref="InvalidOperationException">The table is read-only.</exception>
		/// <exception cref="SEHException">An error occurs within the Luau VM.</exception>
		public void RawSet(object key, object? value) {
			ObjectDisposedException.ThrowIf(_state == null, this);
			_state.EnterLock();
			int originalTop = _state.GetTop();
			try {
				if (!_state.CheckStack(3)) throw _state.EError("Stack overflow! Unable to load the values needed to write to the table.");

				_state.GetRef(_ref);
				if (_state.GetTableReadOnly(-1)) {
					_state.Pop();
					throw new InvalidOperationException("This table is read-only.");
				}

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
		/// <param name="key">The object to index the table with. Can be any Luau-compatible object, but <see cref="string"/> and <see cref="int"/> are the best options.</param>
		/// <exception cref="SEHException">An error occurs within the Luau VM.</exception>
		public T? RawGet<T>(object key) {
			ObjectDisposedException.ThrowIf(_state == null, this);
			_state.EnterLock();
			int originalTop = _state.GetTop();
			try {
				if (!_state.CheckStack(3)) throw _state.EError("Stack overflow! Unable to load the values needed to read from the table.");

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
		/// <param name="key">The object to index the table with. Can be any Luau-compatible object, but <see cref="string"/> and <see cref="int"/> are the best options.</param>
		/// <param name="value">The value to assign, or <see langword="null"/> to erase the value.</param>
		/// <exception cref="InvalidOperationException">The table is read-only.</exception>
		/// <exception cref="SEHException">An error occurs within the Luau VM.</exception>
		public void RawSet<T>(object key, T? value) {
			ObjectDisposedException.ThrowIf(_state == null, this);
			_state.EnterLock();
			int originalTop = _state.GetTop();
			try {
				if (!_state.CheckStack(3)) throw _state.EError("Stack overflow! Unable to load the values needed to write to the table.");

				_state.GetRef(_ref);
				if (_state.GetTableReadOnly(-1)) {
					_state.Pop();
					throw new InvalidOperationException("This table is read-only.");
				}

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
		/// Accesses this table using <see cref="LuauState.RawGetField(int, string)"/>.
		/// <para/>
		/// This is the best method to use when reading string keys from a table. Bypasses <c>__index</c>.
		/// </summary>
		/// <param name="key">The string key of the field.</param>
		public T? RawGetField<T>(string key) {
			ObjectDisposedException.ThrowIf(_state == null, this);
			ArgumentNullException.ThrowIfNull(key);

			_state.EnterLock();
			int originalTop = _state.GetTop();
			try {
				if (!_state.CheckStack(2)) throw _state.EError("Stack overflow! Unable to load the values needed to read from the table.");
				_state.GetRef(_ref);
				_state.RawGetField(-1, key);
				_state.TryToObject(-1, out T? result);
				return result;
			} finally {
				_state.SetTop(originalTop);
				_state.ExitLock();
			}
		}

		/// <summary>
		/// Accesses this table using <see cref="LuauState.RawSetField(int, string)"/>.
		/// <para/>
		/// This is the best method to use when writing string keys to a table. Bypasses <c>__newindex</c>.
		/// </summary>
		/// <param name="key">The string key of the field.</param>
		/// <param name="value">The value to assign, or <see langword="null"/> to erase the value.</param>
		public void RawSetField<T>(string key, T? value) {
			ObjectDisposedException.ThrowIf(_state == null, this);
			ArgumentNullException.ThrowIfNull(key);

			_state.EnterLock();
			int originalTop = _state.GetTop();
			try {
				if (!_state.CheckStack(2)) throw _state.EError("Stack overflow! Unable to load the values needed to write to the table.");
				_state.GetRef(_ref);
				if (_state.GetTableReadOnly(-1)) {
					_state.Pop();
					throw new InvalidOperationException("This table is read-only.");
				}

				_state.Push(value);
				_state.RawSetField(-2, key);
			} finally {
				_state.SetTop(originalTop);
				_state.ExitLock();
			}
		}

		/// <summary>
		/// <strong>Danger:</strong> This uses Luau's indexing semantics; <em>1</em> is the first index, <em>not 0!</em>
		/// <para/>
		/// Accesses this table using <see cref="LuauState.RawGetI(int, int)"/>.
		/// <para/>
		/// This is the best method to use when reading integer keys from a table. Bypasses <c>__index</c>.
		/// </summary>
		/// <param name="key">The integer key of the field.</param>
		/// <param name="yesIKnow1IsTheStart">Set to true to disable the error that occurs when <paramref name="key"/> is set to 0.</param>
		public T? RawGetI<T>(int key, bool yesIKnow1IsTheStart = false) {
			ObjectDisposedException.ThrowIf(_state == null, this);
			if (key == 0 && !yesIKnow1IsTheStart) throw new ArgumentOutOfRangeException(nameof(key), $"A key of 0 was input, but Luau arrays index starting at [1], not from [0]. If this is intentional, set the avidly named {nameof(yesIKnow1IsTheStart)} parameter to true.");

			_state.EnterLock();
			int originalTop = _state.GetTop();
			try {
				if (!_state.CheckStack(2)) throw _state.EError("Stack overflow! Unable to load the values needed to read from the table.");
				_state.GetRef(_ref);
				_state.RawGetI(-1, key);
				_state.TryToObject(-1, out T? result);
				return result;
			} finally {
				_state.SetTop(originalTop);
				_state.ExitLock();
			}
		}

		/// <summary>
		/// <strong>Danger:</strong> This uses Luau's indexing semantics; <em>1</em> is the first index, <em>not 0!</em>
		/// <para/>
		/// Accesses this table using <see cref="LuauState.RawSetI(int, int)"/>.
		/// <para/>
		/// This is the best method to use when writing integer keys to a table. Bypasses <c>__newindex</c>.
		/// </summary>
		/// <param name="key">The integer key of the field.</param>
		/// <param name="value">The value to assign, or <see langword="null"/> to erase the value.</param>
		/// <param name="yesIKnow1IsTheStart">Set to true to disable the error that occurs when <paramref name="key"/> is set to 0.</param>
		public void RawSetI<T>(int key, T? value, bool yesIKnow1IsTheStart = false) {
			ObjectDisposedException.ThrowIf(_state == null, this);
			if (key == 0 && !yesIKnow1IsTheStart) throw new ArgumentOutOfRangeException(nameof(key), $"A key of 0 was input, but Luau arrays index starting at [1], not from [0]. If this is intentional, set the avidly named {nameof(yesIKnow1IsTheStart)} parameter to true.");

			_state.EnterLock();
			int originalTop = _state.GetTop();
			try {
				if (!_state.CheckStack(2)) throw _state.EError("Stack overflow! Unable to load the values needed to write to the table.");
				_state.GetRef(_ref);
				if (_state.GetTableReadOnly(-1)) {
					_state.Pop();
					throw new InvalidOperationException("This table is read-only.");
				}

				_state.Push(value);
				_state.RawSetI(-2, key);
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
				if (!_state.CheckStack(1)) throw _state.EError("Stack overflow! Unable to load the values needed to push the table.");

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
				if (!_state.CheckStack(1)) throw _state.EError("Stack overflow! Unable to load the values needed to push the table.");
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
		/// Reads this table into an array. This assumes the table is an array-like table, using the same behavior as a Luau
		/// <c>for i = 1, #table do</c> loop to read the values. This is "unsafe" because there is no actual way to discern this
		/// as the truth, and so dictionaries or mixed index tables will read incorrectly.
		/// <para/>
		/// If a value in the table is the wrong type, this will fail, but it can optionally be configured to raise an error instead.
		/// Note that this translates indices so <paramref name="result"/>[0] is the same as <c>table[1]</c>
		/// <para/>
		/// This will invoke metamethods, which may have a performance drawback. If this is undesirable, use <see cref="ToArrayRawUnsafe{T}"/> instead.
		/// </summary>
		/// <typeparam name="T"></typeparam>
		/// <param name="result">The resulting table, if successful.</param>
		/// <param name="allowNil">If <see langword="true"/>, <c>nil</c> can be translated to <see langword="null"/> in reference types, or to <see langword="default"/> in value types.</param>
		/// <param name="errorOnTypeMismatch">If <see langword="true"/>, raise an exception if a value isn't read due to being the wrong type. Otherwise, this just fails.</param>
		/// <returns></returns>
		public bool ToArrayUnsafe<T>([NotNullWhen(true)] out T?[]? result, bool allowNil, bool errorOnTypeMismatch = false) {
			ObjectDisposedException.ThrowIf(_state == null, this);
			_state.EnterLock();
			try {
				if (!_state.CheckStack(2)) throw _state.EError("Stack overflow! Unable to load the values needed to acquire the table's contents.");

				_state.GetRef(_ref);
				int length = _state.ObjLenOverridable(-1);
				if (length > Array.MaxLength) throw new InvalidOperationException("The desired length is greater than the maximum allowed length of a table.");

				result = new T?[length];
				for (int i = 0; i < length; i++) {
					int luauIndex = i + 1;
					_state.PushNumber(luauIndex);
					LuauType readType = _state.GetTable(-2);
					if (readType == LuauType.Nil && allowNil) continue; // Leave default value there.
					if (!_state.TryToObject(-1, out result[i]).HasValue) {
						string richTypeName = _state.RichTypeNameOf(-1);
						_state.Pop(2);
						if (errorOnTypeMismatch) throw new InvalidOperationException($"Unexpected type for table value at Luau index [{luauIndex}] (expected {typeof(T).Name}, got {richTypeName}).");
						result = null;
						return false;
					}
				}

				return true;

			} finally {
				_state.ExitLock();
			}
		}

		/// <summary>
		/// Reads this table into an array. This assumes the table is an array-like table, using the same behavior as a Luau
		/// <c>for i = 1, #table do</c> loop to read the values. This is "unsafe" because there is no actual way to discern this
		/// as the truth, and so dictionaries or mixed index tables will read incorrectly.
		/// <para/>
		/// If a value in the table is the wrong type, this will fail, but it can optionally be configured to raise an error instead.
		/// Note that this translates indices so <paramref name="result"/>[0] is the same as <c>table[1]</c>
		/// <para/>
		/// This will bypass metamethods, making it faster, but it will not respect custom table behavior.
		/// </summary>
		/// <typeparam name="T"></typeparam>
		/// <param name="result">The resulting table, if successful.</param>
		/// <param name="allowNil">If <see langword="true"/>, <c>nil</c> can be translated to <see langword="null"/> in reference types, or to <see langword="default"/> in value types.</param>
		/// <param name="errorOnTypeMismatch">If <see langword="true"/>, raise an exception if a value isn't read due to being the wrong type. Otherwise, this just fails.</param>
		/// <returns></returns>
		public bool ToArrayRawUnsafe<T>([NotNullWhen(true)] out T?[]? result, bool allowNil, bool errorOnTypeMismatch = false) {
			ObjectDisposedException.ThrowIf(_state == null, this);
			_state.EnterLock();
			try {
				if (!_state.CheckStack(2)) throw _state.EError("Stack overflow! Unable to load the values needed to acquire the table's contents.");

				_state.GetRef(_ref);
				int length = _state.ObjLen(-1);
				if (length > Array.MaxLength) throw new InvalidOperationException("The desired length is greater than the maximum allowed length of a table.");

				result = new T?[length];
				for (int i = 0; i < length; i++) {
					int luauIndex = i + 1;
					LuauType readType = _state.RawGetI(-2, luauIndex);
					if (readType == LuauType.Nil && allowNil) continue; // Leave default value there.
					if (!_state.TryToObject(-1, out result[i]).HasValue) {
						string richTypeName = _state.RichTypeNameOf(-1);
						_state.Pop(2);
						if (errorOnTypeMismatch) throw new InvalidOperationException($"Unexpected type for table value at Luau index [{luauIndex}] (expected {typeof(T).Name}, got {richTypeName}).");
						result = null;
						return false;
					}
				}

				return true;

			} finally {
				_state.ExitLock();
			}
		}


		/// <summary>
		/// Reads this table as a dictionary. When possible, this will use <c>__iter</c>. For universal compatibility, the <paramref name="iteratorKeyIndex"/>
		/// and <paramref name="iteratorValueIndex"/> ordinals are used when <c>__iter</c> is available.
		/// <para/>
		/// This will invoke metamethods, which may have a performance drawback. If this is undesirable, use <see cref="ToDictionaryRawUnsafe"/> instead.
		/// </summary>
		/// <typeparam name="TKey"></typeparam>
		/// <typeparam name="TValue"></typeparam>
		/// <param name="result">The resulting table, if successful.</param>
		/// <param name="allowNil">If <see langword="true"/>, <c>nil</c> can be translated to <see langword="null"/> in reference types, or to <see langword="default"/> in value types.</param>
		/// <param name="errorOnTypeMismatch">If <see langword="true"/>, raise an exception if a value isn't read due to being the wrong type. Otherwise, this just fails.</param>
		/// <param name="iteratorKeyIndex">If <c>__iter</c> is used, this indicates the ordinal of the "key" to read. This is because <c>__iter</c> can return any number of varargs (<c>for v1, v2, v3, ..., vN in tbl do</c>), so this is the vararg index, with 1 being the first. <strong>This is ignored if there is no <c>__iter</c> metamethod.</strong></param>
		/// <param name="iteratorValueIndex">If <c>__iter</c> is used, this indicates the ordinal of the "value" to read. This is because <c>__iter</c> can return any number of varargs (<c>for v1, v2, v3, ..., vN in tbl do</c>), so this is the vararg index, with 1 being the first. <strong>This is ignored if there is no <c>__iter</c> metamethod.</strong></param>
		/// <returns></returns>
		public bool ToDictionaryUnsafe<TKey, TValue>([NotNullWhen(true)] out Dictionary<TKey, TValue>? result, bool allowNil, bool errorOnTypeMismatch = false, int iteratorKeyIndex = 1, int iteratorValueIndex = 2) where TKey : notnull {
			ObjectDisposedException.ThrowIf(_state == null, this);
			_state.EnterLock();
			try {
				if (!_state.CheckStack(2)) throw _state.EError("Stack overflow! Unable to load the values needed to acquire the table's contents.");

				PushToStack();
				LuauIterator iterator = new LuauIterator(_state, -1, false);
				_state.Pop();

				if (!iterator.IsUsingIter) {
					iteratorKeyIndex = 1;
					iteratorValueIndex = 2;
				}

				result = [];
				int top = _state.GetTop();
				while (iterator.MoveNext()) {
					int pushed = iterator.PushCurrent();
					LuauType? keyType = _state.TryToObject(top + iteratorKeyIndex, out TKey? key);
					LuauType? valueType = _state.TryToObject(top + iteratorValueIndex, out TValue? value);

					if (keyType == null) {
						if (errorOnTypeMismatch) {
							throw _state.EError($"Key type is not correct (expected {typeof(TKey)}, got {_state.RichTypeNameOf(top + iteratorKeyIndex)}).");
						} else {
							result = null;
							return false;
						}
					}

					if (valueType == null) {
						if (errorOnTypeMismatch) {
							throw _state.EError($"Value type is not correct (expected {typeof(TValue)}, got {_state.RichTypeNameOf(top + iteratorValueIndex)}).");
						} else {
							result = null;
							return false;
						}
					}

					// NOW pop the values since I won't be using them anymore:
					_state.Pop(pushed);

					if (key == null) throw _state.EError($"Keys cannot be nil.");
					if (value == null && !allowNil) {
						if (errorOnTypeMismatch) {
							throw _state.EError("Nil values are not allowed in this table.");
						} else {
							result = null;
							return false;
						}
					}

					result.Add(key, value!);
				}

				return true;

			} finally {
				_state.ExitLock();
			}
		}


		/// <summary>
		/// Reads this table as a dictionary. This uses the <c>next()</c> iterator in all cases.
		/// <para/>
		/// This will <strong>not</strong> invoke metamethods. If this is undesirable, use <see cref="ToDictionaryUnsafe"/> instead.
		/// </summary>
		/// <typeparam name="TKey"></typeparam>
		/// <typeparam name="TValue"></typeparam>
		/// <param name="result">The resulting table, if successful.</param>
		/// <param name="allowNil">If <see langword="true"/>, <c>nil</c> can be translated to <see langword="null"/> in reference types, or to <see langword="default"/> in value types.</param>
		/// <param name="errorOnTypeMismatch">If <see langword="true"/>, raise an exception if a value isn't read due to being the wrong type. Otherwise, this just fails.</param>
		/// <returns></returns>
		public bool ToDictionaryRawUnsafe<TKey, TValue>([NotNullWhen(true)] out Dictionary<TKey, TValue>? result, bool allowNil, bool errorOnTypeMismatch = false) where TKey : notnull {
			ObjectDisposedException.ThrowIf(_state == null, this);
			_state.EnterLock();
			try {
				if (!_state.CheckStack(2)) throw _state.EError("Stack overflow! Unable to load the values needed to acquire the table's contents.");

				PushToStack();
				int table = _state.GetTop();

				result = [];
				_state.PushNil();
				while (_state.Next(table)) {
					LuauType? keyType = _state.TryToObject(-2, out TKey? key);
					LuauType? valueType = _state.TryToObject(-1, out TValue? value);

					if (keyType == null) {
						if (errorOnTypeMismatch) {
							throw _state.EError($"Key type is not correct (expected {typeof(TKey)}, got {_state.RichTypeNameOf(-2)}).");
						} else {
							result = null;
							return false;
						}
					}

					if (valueType == null) {
						if (errorOnTypeMismatch) {
							throw _state.EError($"Value type is not correct (expected {typeof(TValue)}, got {_state.RichTypeNameOf(-1)}).");
						} else {
							result = null;
							return false;
						}
					}

					// Pop value, keep key, now that errors are emitted.
					_state.Pop(1);

					if (key == null) throw _state.EError($"Keys cannot be nil.");
					if (value == null && !allowNil) {
						if (errorOnTypeMismatch) {
							throw _state.EError("Nil values are not allowed in this table.");
						} else {
							result = null;
							return false;
						}
					}

					result.Add(key, value!);
				}

				return true;

			} finally {
				_state.ExitLock();
			}
		}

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
				if (!_state.CheckStack(2)) throw _state.EError("Stack overflow! Unable to load the values needed to push the tables.");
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
		/// Compares this table to the provided <paramref name="other"/> using <see cref="LuauState.LessThan(int, int)"/> and
		/// its siblings to determine their ordering. This will invoke the <c>__lt</c> or <c>__le</c> metamethods when applicable
		/// and available, but may fail otherwise.
		/// </summary>
		/// <param name="other"></param>
		/// <returns></returns>
		public int CompareTo(StrongTableReference? other) {
			if (other is null || other._state == null) return 1;
			if (_state == null) return -1;

			_state.EnterLock();
			try {
				if (!_state.CheckStack(2)) throw _state.EError("Stack overflow! Unable to load the values needed to push the tables.");
				_state.GetRef(_ref);
				_state.GetRef(other._ref);
				if (_state.LessThan(-2, -1)) {
					_state.Pop(2);
					return -1;
				} else if (_state.LessThanOrEqual(-2, -1)) {
					// ^ Don't use equal. We need the semantics associated with comparison, which means using comparison metamethods.
					// __eq is never involved when sorting stuff in Luau. That said, since we know it's not less than,
					// this does mean it is equal:
					_state.Pop(2);
					return 0;
				} else {
					_state.Pop(2);
					return 1;
				}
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
				if (!_state.CheckStack(2)) throw _state.EError("Stack overflow! Unable to load the values needed to push the tables.");
				_state.GetRef(_ref);
				_state.GetRef(other._ref);
				bool equal = _state.RawEqual(-1, -2);
				_state.Pop(2);
				return equal;
			} finally {
				_state.ExitLock();
			}
		}

		/// <summary>
		/// Compares if the <paramref name="left"/> table is equal to the <paramref name="right"/> table.
		/// When available and applicable, this will use the <c>__eq</c> metamethod.
		/// </summary>
		/// <param name="left"></param>
		/// <param name="right"></param>
		/// <returns></returns>
		public static bool operator ==(StrongTableReference? left, StrongTableReference? right) {
			if (left is null && right is null) return true;
			if (left is null || right is null) return false;
			return left.Equals(right);
		}

		/// <summary>
		/// Compares if the <paramref name="left"/> table is not equal to the <paramref name="right"/> table.
		/// When available and applicable, this will use the <c>__eq</c> metamethod.
		/// </summary>
		/// <param name="left"></param>
		/// <param name="right"></param>
		/// <returns></returns>
		public static bool operator !=(StrongTableReference? left, StrongTableReference? right) => !(left == right);

		/// <summary>
		/// Compares if the <paramref name="left"/> table is less than the <paramref name="right"/> table.
		/// When available and applicable, this will use the <c>__lt</c> metamethod.
		/// </summary>
		/// <param name="left"></param>
		/// <param name="right"></param>
		/// <returns></returns>
		public static bool operator <(StrongTableReference left, StrongTableReference right) {
			return left is null ? right is not null : left.CompareTo(right) < 0;
		}

		/// <summary>
		/// Compares if the <paramref name="left"/> table is less than or equal to the <paramref name="right"/> table.
		/// When available and applicable, this will use the <c>__le</c> metamethod, or the <c>__lt</c> metamethod otherwise.
		/// </summary>
		/// <param name="left"></param>
		/// <param name="right"></param>
		/// <returns></returns>
		public static bool operator <=(StrongTableReference left, StrongTableReference right) {
			return left is null || left.CompareTo(right) <= 0;
		}

		/// <summary>
		/// Compares if the <paramref name="left"/> table is greater than the <paramref name="right"/> table.
		/// When available and applicable, this will use the <c>__lt</c> metamethod.
		/// </summary>
		/// <remarks>
		/// It is not a mistake that this greater than operator says it will use the <c>__le</c>/<c>__lt</c> metamethods.
		/// Luau and base Lua both implement the greater than (or equal to) comparisons by using the less than comparisons.
		/// With respect to float-like comparisons (think <see cref="float.NaN"/> equality), this is why it is especially vital
		/// for tables to implement both <c>__lt</c> <em>and</em> <c>__le</c>.
		/// </remarks>
		/// <param name="left"></param>
		/// <param name="right"></param>
		/// <returns></returns>
		public static bool operator >(StrongTableReference left, StrongTableReference right) {
			return left is not null && left.CompareTo(right) > 0;
		}

		/// <summary>
		/// Compares if the <paramref name="left"/> table is greater than or equal to the <paramref name="right"/> table.
		/// When available and applicable, this will use the <c>__le</c> metamethod, or the <c>__lt</c> metamethod otherwise.
		/// </summary>
		/// <remarks>
		/// It is not a mistake that this greater than operator says it will use the <c>__le</c>/<c>__lt</c> metamethods.
		/// Luau and base Lua both implement the greater than (or equal to) comparisons by using the less than comparisons.
		/// With respect to float-like comparisons (think <see cref="float.NaN"/> equality), this is why it is especially vital
		/// for tables to implement both <c>__lt</c> <em>and</em> <c>__le</c>.
		/// </remarks>
		/// <param name="left"></param>
		/// <param name="right"></param>
		/// <returns></returns>
		public static bool operator >=(StrongTableReference left, StrongTableReference right) {
			return left is null ? right is null : left.CompareTo(right) >= 0;
		}

	}
}
