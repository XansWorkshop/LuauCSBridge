using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;

namespace Luau.Native {

	/// <summary>
	/// A helper class containing unsafe methods that convert enums to and from integer values, granted the type is known ahead of time.
	/// These methods are absurdly faster than <see cref="Convert.ChangeType(object?, Type)"/>, often providing upwards of a 1000%+
	/// performance increase.
	/// </summary>
	public static class EnumIntConverter {

		/// <summary>
		/// Converts the value of an enum into a <see cref="ulong"/> regardless of the underlying type.
		/// <para/>
		/// This method is significantly faster (>1000%) than using <see cref="Convert.ChangeType"/>.
		/// </summary>
		/// <typeparam name="T">The type of enum that is involved in the conversion.</typeparam>
		/// <param name="value">The enum value that will be returned as an integer.</param>
		/// <param name="sizeBits">The actual size of the native value, in bits.</param>
		/// <returns></returns>
		/// <exception cref="NotSupportedException">The underlying type is unrecognized by size. Currently, only 8 bit, 16 bit, 32 bit, and 64 bit enums are recognized.</exception>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static unsafe ulong EnumAsUInt64<T>(this T value) where T : unmanaged, Enum {
			// Enums can only extend certain types so we can use this to our advantage.
			unchecked {
				return sizeof(T) switch {
					1 => *((byte*)&value),
					2 => *((ushort*)&value),
					4 => *((uint*)&value),
					8 => *((ulong*)&value),
					_ => throw new NotSupportedException("Unsupported number of bytes in this value.")
				};
			}
		}

		/// <summary>
		/// Converts the provided <see cref="ulong"/> value into <typeparamref name="T"/>.
		/// <para/>
		/// This method is significantly faster (>1000%) than using <see cref="Convert.ChangeType"/>, but
		/// this speed gain is only really useful in the range of millions of invocations.
		/// </summary>
		/// <typeparam name="T">The type of enum that is involved in the conversion.</typeparam>
		/// <param name="value">The integer value to convert into the provided enum type <typeparamref name="T"/>.</param>
		/// <returns></returns>
		/// <exception cref="OverflowException">If the <paramref name="value"/> does not fit within the value of <typeparamref name="T"/>. Note that the signed/unsigned distinction is not present; only the available amount of bits is factored in.</exception>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static unsafe T UInt64AsEnum<T>(this ulong value) where T : unmanaged, Enum {
			unchecked {
				// ^ I throw my own overflows.
				switch (sizeof(T)) {
					case 1:
						byte value8 = (byte)value;
						return (value & 0xFF) == value ? *((T*)&value8) : throw new OverflowException();
					case 2:
						ushort value16 = (ushort)value;
						return (value & 0xFFFF) == value ? *((T*)&value16) : throw new OverflowException();
					case 4:
						uint value32 = (uint)value;
						return (value & 0xFFFFFFFF) == value ? *((T*)&value32) : throw new OverflowException();
					case 8:
						return *((T*)&value);
					default:
						throw new NotSupportedException();
				}
			}
		}

	}
}
