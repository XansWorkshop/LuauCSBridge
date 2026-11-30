using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Text;

using Luau.Implementation.Wrapper;
using Luau.Implementation.Wrapper.TypeManagement;

namespace Luau.API.Types {

	/// <summary>
	/// Represents a reference to a (light) userdata. In general, this is intended to represent userdata that has an unrecognized
	/// type tag (or, one which does not belong to a C# type), however it is possible to use this to hold a reference to C# types 
	/// represented as userdata as well, since all this type does is wrap a userdata without care for what it really is.
	/// <para/>
	/// Disposing of this instance will free the reference to the table and to the <see cref="LuauState"/>. If this was the last thing
	/// keeping the <see cref="LuauState"/> alive, it may allow the state to be closed.
	/// <para/>
	/// This provides operator overloads. These overloads make use of metamethods when applicable, for instance 
	/// <see cref="Equals(StrongUserdataReference?)"/> will call the <c>__eq</c> metamethod in the same circumstances that Luau would use it.
	/// The <c>__lt</c> and <c>__le</c> metamethods are also supported. Arithmetic overloads are not supported, however.
	/// </summary>
	public unsafe sealed class StrongUserdataReference : IDisposable, IEquatable<StrongUserdataReference>, IComparable<StrongUserdataReference> {

		/// <summary>
		/// If <see langword="true"/>, this is light userdata.
		/// </summary>
		public bool IsLight => size == 0;

		/// <summary>
		/// If this is a normal userdata, this is the size of its memory block in bytes. For light userdata, this is 0.
		/// </summary>
		public readonly size_t size;

		/// <summary>
		/// The memory address of the data in this userdata. If this is a light userdata, this is its literal value.
		/// </summary>
		public readonly unsafe void* address;

		/// <summary>
		/// The type tag of this userdata.
		/// </summary>
		public readonly int tag;

		/// <summary>
		/// The state that the userdata belongs to, to keep it alive.
		/// </summary>
		private readonly LuauState? _state;

		/// <summary>
		/// The reference number keeping the state and this userdata alive, if it's a standard userdata.
		/// </summary>
		private int _ref;

		/// <summary>
		/// Returns <see langword="true"/> if this <see cref="StrongFunctionReference"/> is valid, which means its state is alive,
		/// and the reference is not nil.
		/// </summary>
		[MemberNotNullWhen(true, nameof(_state))]
		public bool IsValid => IsLight || (_state != null && _state.IsLive && _ref != 0);

		/// <summary>
		/// Create a new <see cref="StrongUserdataReference"/> using a <see cref="LuauState"/> and an index on the Luau stack.
		/// <para/>
		/// For safety, this will pin a reference to <c>userdata</c> values to prevent them from being garbage collected,
		/// and to prevent their parent state from being destroyed. When disposed or garbage collected, this reference will
		/// be freed.
		/// </summary>
		/// <param name="state">The <see cref="LuauState"/> that the data belongs to.</param>
		/// <param name="index">The index of the userdata on the stack.</param>
		public StrongUserdataReference(LuauState state, int index) {
			state.EnterLock();
			try {
				_state = state;
				index = state.AbsoluteIndex(index);
				if (state.IsUserdata(index)) {
					if (!_state.CheckStack(1)) throw _state.EError("Stack overflow! Unable to load the values needed to push the userdata.");

					size = (size_t)state.ObjLen(index);
					address = state.ToUserdata(index);
					tag = state.GetUserdataTag(index);

					state.IncreaseRefCount();
					state.PushValue(index);
					_ref = state.Ref();

				} else if (state.IsLightUserdata(index)) {
					size = 0;
					address = state.ToLightUserdata(index);
					tag = state.GetLightUserdataTag(index);
				} else {
					throw new ArgumentException($"The value at Luau stack index {index} is not valid.");
				}
			} finally {
				state.ExitLock();
			}
		}

		/// <nodoc/>
		~StrongUserdataReference() => Dispose(false);

		/// <summary>
		/// Pushes this (light) userdata to the Luau stack of the state it was created on. <paramref name="state"/> can be declared
		/// to override the destination, including by moving it to other states.
		/// </summary>
		/// <param name="state"></param>
		/// <exception cref="InvalidOperationException"></exception>
		public void PushToStack(LuauState? state) {
			ObjectDisposedException.ThrowIf(_state == null, this);
			_state.EnterLock();
			try {
				if (!IsValid) {
					throw new InvalidOperationException("This function's parent state has been destroyed, or it is a nil reference.");
				}
				if (!_state.CheckStack(1)) throw _state.EError("Stack overflow! Unable to allocate the space needed to push the userdata.");

				if (IsLight) {
					state ??= _state;
					unsafe {
						state.PushLightUserdataTagged(address, tag);
						return;
					}
				} else {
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
				}
			} finally {
				_state.ExitLock();
			}
		}

		/// <inheritdoc/>
		public override bool Equals(object? obj) => Equals(obj as StrongUserdataReference);

		/// <inheritdoc/>
		public override int GetHashCode() => HashCode.Combine((ssize_t)address);

		/// <summary>
		/// Attempts to intelligently convert this userdata to string. For enums and recognized reference types,
		/// this will use <see cref="Enum.ToString()"/> and <see cref="object.ToString"/> respectively. For unknown
		/// (light) userdatas, this will attempt to find a <c>__tostring</c> metamethod and invoke it, or return 
		/// the string literal <c>"userdata @ 0x0123456789ABCDEF"</c> (n.b. on light userdata, the "userdata @"
		/// is omitted so it's just the address).
		/// </summary>
		/// <returns></returns>
		public override string ToString() {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			_state.EnterLock();
			try {
				if (!_state.CheckStack(1)) throw _state.EError("Stack overflow! Unable to allocate the space needed to push the userdata.");

				_state.GetRef(_ref);
				string result = _state.ToStringRich(-1, true);
				_state.Pop();
				return result;
			} finally {
				_state.ExitLock();
			}
		}

		/// <inheritdoc/>
		public bool Equals(StrongUserdataReference? other) {
			if (other is null) return false;
			if (_state != other._state) return false;
			if (_state == null) return false;

			_state.EnterLock();
			try {
				if (!_state.CheckStack(2)) throw _state.EError("Stack overflow! Unable to allocate the space needed to compare the userdatas.");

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
		/// The same as using <see cref="LuauState.RawEqual(int, int)"/> on this userdata and the other.
		/// Raw equality is Luau's equivalent of C# reference equality.
		/// </summary>
		/// <param name="other"></param>
		/// <returns></returns>
		public bool RawEquals(StrongUserdataReference? other) {
			if (other is null) return false;
			if (_state != other._state) return false;
			if (_state == null) return false; // A destroyed function is never equal to anything.
			_state.EnterLock();
			try {
				if (!_state.CheckStack(2)) throw _state.EError("Stack overflow! Unable to allocate the space needed to compare the userdatas.");

				_state.GetRef(_ref);
				_state.GetRef(other._ref);
				bool equal = _state.RawEqual(-1, -2);
				_state.Pop(2);
				return equal;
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
			if (_state != null) {
				_state.EnterLock();
				try {
					if (_ref != 0) {
						_state.Unref(_ref);
						_ref = 0;
						_state.DecrementRefCount();
					}
				} finally {
					_state.ExitLock();
				}
			}
		}

		/// <summary>
		/// Compares this instance to the provided <paramref name="other"/> instance using metamethods when applicable.
		/// </summary>
		/// <param name="other"></param>
		/// <returns></returns>
		public int CompareTo(StrongUserdataReference? other) {
			if (other is null || other._state == null) return 1;
			if (_state == null) return -1;

			_state.EnterLock();
			try {
				if (!_state.CheckStack(2)) throw _state.EError("Stack overflow! Unable to allocate the space needed to compare the userdatas.");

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
#pragma warning restore IDE0060

		/// <summary>
		/// Compares if the <paramref name="left"/> userdata is equal to the <paramref name="right"/> userdata.
		/// When available and applicable, this will use the <c>__eq</c> metamethod.
		/// </summary>
		/// <param name="left"></param>
		/// <param name="right"></param>
		/// <returns></returns>
		public static bool operator ==(StrongUserdataReference? left, StrongUserdataReference? right) {
			if (left is null && right is null) return true;
			if (left is null || right is null) return false;
			return left.Equals(right);
		}

		/// <summary>
		/// Compares if the <paramref name="left"/> userdata is not equal to the <paramref name="right"/> userdata.
		/// When available and applicable, this will use the <c>__eq</c> metamethod.
		/// </summary>
		/// <param name="left"></param>
		/// <param name="right"></param>
		/// <returns></returns>
		public static bool operator !=(StrongUserdataReference? left, StrongUserdataReference? right) => !(left == right);

		/// <summary>
		/// Compares if the <paramref name="left"/> userdata is less than the <paramref name="right"/> userdata.
		/// When available and applicable, this will use the <c>__lt</c> metamethod.
		/// </summary>
		/// <param name="left"></param>
		/// <param name="right"></param>
		/// <returns></returns>
		public static bool operator <(StrongUserdataReference left, StrongUserdataReference right) {
			return left is null ? right is not null : left.CompareTo(right) < 0;
		}

		/// <summary>
		/// Compares if the <paramref name="left"/> userdata is less than or equal to the <paramref name="right"/> userdata.
		/// When available and applicable, this will use the <c>__le</c> metamethod, or the <c>__lt</c> metamethod otherwise.
		/// </summary>
		/// <param name="left"></param>
		/// <param name="right"></param>
		/// <returns></returns>
		public static bool operator <=(StrongUserdataReference left, StrongUserdataReference right) {
			return left is null || left.CompareTo(right) <= 0;
		}

		/// <summary>
		/// Compares if the <paramref name="left"/> userdata is greater than the <paramref name="right"/> userdata.
		/// When available and applicable, this will use the <c>__lt</c> metamethod.
		/// </summary>
		/// <remarks>
		/// It is not a mistake that this greater than operator says it will use the <c>__le</c>/<c>__lt</c> metamethods.
		/// Luau and base Lua both implement the greater than (or equal to) comparisons by using the less than comparisons.
		/// With respect to float-like comparisons (think <see cref="float.NaN"/> equality), this is why it is especially vital
		/// for userdatas to implement both <c>__lt</c> <em>and</em> <c>__le</c>.
		/// </remarks>
		/// <param name="left"></param>
		/// <param name="right"></param>
		/// <returns></returns>
		public static bool operator >(StrongUserdataReference left, StrongUserdataReference right) {
			return left is not null && left.CompareTo(right) > 0;
		}

		/// <summary>
		/// Compares if the <paramref name="left"/> userdata is greater than or equal to the <paramref name="right"/> userdata.
		/// When available and applicable, this will use the <c>__le</c> metamethod, or the <c>__lt</c> metamethod otherwise.
		/// </summary>
		/// <remarks>
		/// It is not a mistake that this greater than operator says it will use the <c>__le</c>/<c>__lt</c> metamethods.
		/// Luau and base Lua both implement the greater than (or equal to) comparisons by using the less than comparisons.
		/// With respect to float-like comparisons (think <see cref="float.NaN"/> equality), this is why it is especially vital
		/// for userdatas to implement both <c>__lt</c> <em>and</em> <c>__le</c>.
		/// </remarks>
		/// <param name="left"></param>
		/// <param name="right"></param>
		/// <returns></returns>
		public static bool operator >=(StrongUserdataReference left, StrongUserdataReference right) {
			return left is null ? right is null : left.CompareTo(right) >= 0;
		}
	}
}
