using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace Luau.Native {

	/// <summary>
	/// A helper class containing unsafe methods that convert enums to and from integer values, granted the type is known ahead of time.
	/// These methods are inconcievably faster than <see cref="Convert.ChangeType(object?, Type)"/>, often providing upwards of a 1000%+
	/// performance increase.
	/// </summary>
	public static class EnumIntConverter {

		private static readonly MethodInfo ENUM_AS_UINT64_INTERMEDIARY = typeof(EnumIntConverter).GetMethod(nameof(EnumAsUInt64Intermediary), BindingFlags.NonPublic | BindingFlags.Static)!;
		private static readonly Dictionary<Type, Func<Enum, ulong>> CACHED_BOX_CONVERTERS = [];

		/// <summary>
		/// Converts the value of an enum into a <see cref="ulong"/> regardless of the underlying type.
		/// </summary>
		/// <typeparam name="T">The type of enum that is involved in the conversion.</typeparam>
		/// <param name="value">The enum value that will be returned as an integer.</param>
		/// <returns></returns>
		/// <exception cref="NotSupportedException">The underlying type is unrecognized by size. Currently, only 8 bit, 16 bit, 32 bit, and 64 bit enums are recognized.</exception>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static unsafe ulong EnumAsUInt64<T>(T value) where T : unmanaged, Enum {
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
		/// Converts the value of an enum into a <see cref="ulong"/> regardless of the underlying type.
		/// <para/>
		/// Note that this variation is significantly slower than its generic counterpart, especially on the first invocation.
		/// </summary>
		/// <param name="value">The enum value that will be returned as an integer.</param>
		/// <returns></returns>
		/// <exception cref="NotSupportedException">The underlying type is unrecognized by size. Currently, only 8 bit, 16 bit, 32 bit, and 64 bit enums are recognized.</exception>
		public static ulong EnumAsUInt64(Enum value) {
			ArgumentNullException.ThrowIfNull(value);
			Type type = value.GetType();
			if (!CACHED_BOX_CONVERTERS.TryGetValue(type, out Func<Enum, ulong>? function)) {
				function = ENUM_AS_UINT64_INTERMEDIARY.MakeGenericMethod(type).CreateDelegate<Func<Enum, ulong>>();
				CACHED_BOX_CONVERTERS[type] = function;
			}
			return function(value);
		}

		private static ulong EnumAsUInt64Intermediary<T>(Enum value) where T : unmanaged, Enum {
			ref T byref = ref Unsafe.Unbox<T>(value);
			return EnumAsUInt64(byref);
		}

		/// <summary>
		/// Converts the provided <see cref="ulong"/> value into <typeparamref name="TEnum"/>.
		/// </summary>
		/// <typeparam name="TEnum">The type of enum that is involved in the conversion.</typeparam>
		/// <param name="value">The integer value to convert into the provided enum type <typeparamref name="TEnum"/>.</param>
		/// <returns></returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static unsafe TEnum UInt64AsEnum<TEnum>(ulong value) where TEnum : unmanaged, Enum {
			unchecked {
				if (BitConverter.IsLittleEndian) {
					return *(TEnum*)(&value);

				} else {
					int size = sizeof(TEnum);
					if (size == 1) {
						byte addr = (byte)value;
						return *(TEnum*)(&addr);

					} else if (size == 2) {
						ushort addr = (ushort)value;
						return *(TEnum*)(&addr);

					} else if (size == 4) {
						uint addr = (uint)value;
						return *(TEnum*)(&addr);

					} else if (size == 8) {
						ulong addr = (ulong)value;
						return *(TEnum*)(&addr);

					} else {
						throw new NotSupportedException();
					}
				}
			}
		}

		/// <summary>
		/// Returns true if the enum is backed by a signed type.
		/// </summary>
		/// <typeparam name="TEnum"></typeparam>
		/// <returns></returns>
		public static bool IsEnumSignedType<TEnum>() where TEnum : unmanaged, Enum {
			TypeCode tc = Type.GetTypeCode(Enum.GetUnderlyingType(typeof(TEnum)));
			return tc is TypeCode.SByte or TypeCode.Int16 or TypeCode.Int32 or TypeCode.Int64;
		}

	}
}
