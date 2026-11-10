using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Text;

using Luau.Interop.Wrapper;
using Luau.Native;

namespace Luau.API.Types {

	/// <summary>
	/// Represents a piece of unknown userdata. Note that unlike <see cref="LuauFunctionHandle"/> and <see cref="LuauTableHandle"/>,
	/// this type <strong>can not</strong> be used in Luau-exposed API members.
	/// <para/>
	/// Equality is determined using the same rules as Luau, including via the use of <c>__eq</c> metamethods when available.
	/// </summary>
	public sealed class LuauUnknownUserdataHandle : IDisposable, IEquatable<LuauUnknownUserdataHandle> {

		/// <summary>
		/// If <see langword="true"/>, this is light userdata.
		/// </summary>
		public bool IsLight => size == 0;

		/// <summary>
		/// If this is a normal userdata, this is the size of its memory block, in bytes. For light userdata, this is 0.
		/// </summary>
		public readonly size_t size;

		/// <summary>
		/// The memory address of the data in this userdata.
		/// </summary>
		public readonly size_t address;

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
		/// Returns <see langword="true"/> if this <see cref="LuauFunctionHandle"/> is valid, which means its state is alive,
		/// and the reference is not nil.
		/// </summary>
		[MemberNotNullWhen(true, nameof(_state))]
		public bool IsValid => IsLight || (_state != null && _state.IsLive && _ref != 0);

		/// <summary>
		/// Create a new <see cref="LuauUnknownUserdataHandle"/> using a <see cref="LuauState"/> and an index on the Luau stack.
		/// <para/>
		/// For safety, this will pin a reference to <c>userdata</c> values to prevent them from being garbage collected,
		/// and to prevent their parent state from being destroyed. When disposed or garbage collected, this reference will
		/// be freed.
		/// </summary>
		/// <param name="state">The <see cref="LuauState"/> that the data belongs to.</param>
		/// <param name="index">The index of the userdata on the stack.</param>
		public LuauUnknownUserdataHandle(LuauState state, int index) {
			state.EnterLock();
			try {
				_state = state;
				index = state.AbsoluteIndex(index);
				if (state.IsUserdata(index)) {
					size = (size_t)state.ObjLen(index);
					address = (size_t)state.ToUserdataSafe(index);
					tag = state.GetUserdataTag(index);
					
					state.IncreaseRefCount();
					state.PushValue(index);
					_ref = state.Ref();

				} else if (state.IsLightUserdata(index)) {
					size = 0;
					address = (size_t)state.ToLightUserdataSafe(index);
					tag = state.GetLightUserdataTag(index);
				} else {
					throw new ArgumentException($"The value at Luau stack index {index} is not valid.");
				}
			} finally {
				state.ExitLock();
			}
		}

		/// <nodoc/>
		~LuauUnknownUserdataHandle() => Dispose(false);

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
				if (IsLight) {
					state ??= _state;
					unsafe {
						state.PushLightUserdataTagged((void*)address, tag);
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

		/// <summary>
		/// Attempts to read this userdata as a managed object.
		/// </summary>
		/// <typeparam name="T"></typeparam>
		/// <param name="managed"></param>
		/// <returns></returns>
		public unsafe bool TryGetAsManagedObject<T>([NotNullWhen(true)] out T? managed) {
			managed = default;
			if (address == 0) return false;
			if (size != (size_t)sizeof(UserdataHandle)) return false;
			if (tag >= LuauTypeToIDBinding.GetTagCount()) return false;
			if (tag == 0) return false;

			Type type = LuauTypeToIDBinding.GetTypeByTag(tag);
			if (type.IsEnum) return false;
			if (!type.IsAssignableTo(typeof(T))) return false;

			UserdataHandle* udHandle = (UserdataHandle*)address;
			if (udHandle->type != UserdataType.GCHandle) return false;

			GCHandle gcHandle = GCHandle.FromIntPtr(udHandle->value);
			if (!gcHandle.IsAllocated) return false;

			if (gcHandle.Target is not T instance) return false;
			managed = instance;
			return true;
		}

		/// <summary>
		/// Attempts to read this userdata as a managed object.
		/// </summary>
		/// <typeparam name="T"></typeparam>
		/// <param name="unmanaged"></param>
		/// <returns></returns>
		public unsafe bool TryGetAsUnmanagedObject<T>(out T unmanaged) where T : unmanaged {
			unmanaged = default;
			if (address == 0) return false;
			if (size != (size_t)sizeof(UserdataHandle)) return false;
			if (tag >= LuauTypeToIDBinding.GetTagCount()) return false;
			if (tag == 0) return false;

			Type type = LuauTypeToIDBinding.GetTypeByTag(tag);
			if (type.IsEnum) return false;
			if (!type.IsAssignableTo(typeof(T))) return false;

			UserdataHandle* udHandle = (UserdataHandle*)address;
			if (udHandle->type == UserdataType.GCHandle) return false;

			T* value;
			if (udHandle->type == UserdataType.UnmanagedMemory) {
				value = (T*)udHandle->value; // The value of the handle, interpreted as a T*
			} else if (udHandle->type == UserdataType.TinyUnmanagedMemory) {
				if (sizeof(T) > sizeof(size_t)) throw new InvalidOperationException($"UserdataHandle was TinyUnmanagedMemory but the size of {typeof(T)} doesn't fit. This should never happen in the first place.");
				value = (T*)&udHandle->value; // The address of the value of the handle, interpreted as a T* (the actual field *is* the value)
			} else {
				return false;
			}
			unmanaged = *value;
			return true;
		}

		/// <summary>
		/// Attempts to read this light userdata as a boxed enum. Note that compared to
		/// <see cref="TryGetAsEnum{TEnum}(out TEnum)"/>, this method is significantly slower,
		/// and should be avoided whenever possible.
		/// </summary>
		/// <param name="enum"></param>
		/// <returns></returns>
		public bool TryGetAsEnum([NotNullWhen(true)] out Enum? @enum) {
			@enum = default;
			if (address == 0) return false;
			if (size != 0) return false;
			if (tag >= LuauTypeToIDBinding.GetTagCount()) return false;
			if (tag == 0) return false;

			Type type = LuauTypeToIDBinding.GetTypeByTag(tag);
			if (!type.IsEnum) return false;

			TypeCode typeCode = Type.GetTypeCode(type.GetEnumUnderlyingType());
			switch (typeCode) {
				case TypeCode.SByte:
					@enum = (Enum)Convert.ChangeType((sbyte)address, type);
					return true;
				case TypeCode.Byte:
					@enum = (Enum)Convert.ChangeType((byte)address, type);
					return true;
				case TypeCode.Int16:
					@enum = (Enum)Convert.ChangeType((short)address, type);
					return true;
				case TypeCode.UInt16:
					@enum = (Enum)Convert.ChangeType((ushort)address, type);
					return true;
				case TypeCode.Int32:
					@enum = (Enum)Convert.ChangeType((int)address, type);
					return true;
				case TypeCode.UInt32:
					@enum = (Enum)Convert.ChangeType((uint)address, type);
					return true;
				case TypeCode.Int64:
					@enum = (Enum)Convert.ChangeType((long)address, type);
					return true;
				case TypeCode.UInt64:
					@enum = (Enum)Convert.ChangeType((ulong)address, type);
					return true;
				default:
					throw new NotSupportedException("Unexpected enum underlying type.");
			}
		}

		/// <summary>
		/// Attempts to read this light userdata as an unboxed enum.
		/// </summary>
		/// <param name="enum"></param>
		/// <returns></returns>
		public unsafe bool TryGetAsEnum<TEnum>(out TEnum @enum) where TEnum : unmanaged, Enum {
			@enum = default;
			if (address == 0) return false;
			if (size != 0) return false;
			if (tag >= LuauTypeToIDBinding.GetTagCount()) return false;
			if (tag == 0) return false;

			Type type = LuauTypeToIDBinding.GetTypeByTag(tag);
			if (!type.IsEnum) return false;
			if (type != typeof(TEnum)) return false;

			if (BitConverter.IsLittleEndian) {
				// Fun fact: This is the main benefit of LE and why most processors use it.
				// By having the least significant byte first, casting a pointer to a smaller type
				// (i.e. a byte* to a ulong) will return the lowest byte.
				size_t addressLocal = address;
				@enum = *(TEnum*)(&addressLocal);
				return true;
			} else {
				int size = sizeof(TEnum);
				if (size == 1) {
					byte addr = (byte)address;
					@enum = *(TEnum*)(&addr);
				} else if (size == 2) {
					ushort addr = (ushort)address;
					@enum = *(TEnum*)(&addr);
				} else if (size == 4) {
					uint addr = (uint)address;
					@enum = *(TEnum*)(&addr);
				} else if (size == 8) {
					ulong addr = (ulong)address;
					@enum = *(TEnum*)(&addr);
				} else {
					throw new NotSupportedException();
				}
				return true;
			}
			
		}

		/// <inheritdoc/>
		public override bool Equals(object? obj) => Equals(obj as LuauUnknownUserdataHandle);

		/// <inheritdoc/>
		public override int GetHashCode() => HashCode.Combine(address);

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
			if (TryGetAsEnum(out Enum? @enum)) {
				return @enum.ToString();
			} else if (TryGetAsManagedObject(out object? managed)) {
				return managed.ToString() ?? "null";
			} else {
				_state.EnterLock();
				try {
					_state.GetRef(_ref);
					if (_state.CallMetamethod(-1, "__tostring")) {
						string result = _state.ToString(-1)!;
						_state.Pop(2);
						return result;
					} else {
						_state.Pop(1);
						if (IsLight) {
							return address.ToString("X16");
						} else {
							return $"userdata @ {address:X16}";
						}
					}
				} finally {
					_state.ExitLock();
				}
			}
		}

		/// <inheritdoc/>
		public bool Equals(LuauUnknownUserdataHandle? other) {
			if (other is null) return false;
			if (_state != other._state) return false;
			if (_state == null) return false;

			_state.EnterLock();
			try {
				_state.CheckStack(2);
				_state.GetRef(_ref);
				_state.GetRef(other._ref);
				bool equal = _state.Equal(-1, -2);
				_state.Pop(2);
				return equal;
			} finally{
				_state.ExitLock();
			}
		}

		/// <summary>
		/// The same as using <see cref="LuauState.RawEqual(int, int)"/> on this userdata and the other.
		/// Raw equality is Luau's equivalent of C# reference equality.
		/// </summary>
		/// <param name="other"></param>
		/// <returns></returns>
		public bool RawEquals(LuauUnknownUserdataHandle? other) {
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
		public static bool operator ==(LuauUnknownUserdataHandle? left, LuauUnknownUserdataHandle? right) {
			if (left is null && right is null) return true;
			if (left is null || right is null) return false;
			return left.Equals(right);
		}

		/// <nodoc/>
		public static bool operator !=(LuauUnknownUserdataHandle? left, LuauUnknownUserdataHandle? right) => !(left == right);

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
#pragma warning restore IDE0060
	}
}
