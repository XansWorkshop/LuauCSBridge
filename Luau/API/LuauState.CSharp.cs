using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Text;
using System.Text.RegularExpressions;

using Luau.API.Access;
using Luau.API.Debugging;
using Luau.API.Delegates;
using Luau.API.Types;
using Luau.Implementation.Wrapper;
using Luau.Implementation.Wrapper.TypeManagement;
using Luau.Native;

namespace Luau.API {

	/// <summary>
	/// Additions to <see cref="LuauState"/> that add special, C#-specific functionality.
	/// </summary>
	unsafe partial class LuauState {

		private static bool IsNonBufferArray(Type type) {
			if (type.IsArray && type != typeof(byte[])) return true;
			if (type.IsConstructedGenericType && type.GetGenericTypeDefinition() == typeof(ImmutableArray<>) && type != typeof(ImmutableArray<byte>)) return true;
			if (type == typeof(IEnumerable) && type != typeof(IEnumerable<byte>)) return true;
			return false;
		}

		#region Luau => C#

		/// <summary>
		/// <strong>Note:</strong> This variation of the method is intended for reading parameters.
		/// <para/>
		/// Reads the value at the provided <paramref name="index"/> on the Luau stack as an object reference or struct.
		/// This returns the <see cref="LuauType"/> of the value that was read, or causes this state to error if the value could not be read
		/// specifically due to a type mismatch (i.e. the value on the Luau stack could not be interpreted as an instance of <typeparamref name="T"/>,
		/// or the type was userdata but it could not be cast into an instance of <typeparamref name="T"/>.
		/// <para/>
		/// When the value on the Luau stack is <see cref="LuauType.Nil"/> or <see cref="LuauType.None"/>, the value provided by reference to the 
		/// <paramref name="result"/> parameter is left unchanged. The intent is that its default value is set ahead of time before calling this method. 
		/// However, if <paramref name="allowNil"/> is <see langword="false"/>, a <see langword="nil"/> value will raise an exception instead.
		/// <para/>
		/// In addition to managed objects and unmanaged memory stored as <c>userdata</c>, this also supports all primitive types
		/// (<see cref="bool"/>, <see cref="sbyte"/>, <see cref="byte"/>, <see cref="short"/>, <see cref="ushort"/>, <see cref="int"/>, <see cref="uint"/>,
		/// <see cref="long"/>, <see cref="ulong"/>, <see cref="ssize_t"/>, <see cref="size_t"/>, <see cref="char"/>, <see cref="float"/>, and <see cref="double"/>),
		/// <see cref="byte"/>[], <see cref="Type"/>, <see cref="RuntimeTypeHandle"/>, Vector types (<see cref="Vector2"/>, <see cref="Vector3"/>, <see cref="Vector4"/>, 
		/// <see cref="Vector128{T}"/> of <see cref="float"/>), <see cref="Quaternion"/>, <see cref="Plane"/>, <see cref="string"/>, <see cref="Godot.StringName"/>, 
		/// <see cref="Half"/>, <see cref="decimal"/>, the intermediary types provided by this library (<see cref="StrongFunctionReference"/>, 
		/// <see cref="StrongTableReference"/> (and <see cref="IEnumerable{T}"/> of <see cref="ReadOnlySpan{T}"/> of <see cref="object"/>, which it implements), 
		/// <see cref="StrongUserdataReference"/>, <see cref="LuauState"/>, <see cref="EventHandle"/>, and <see cref="EventConnection"/>). 
		/// <para/>
		/// This also supports boxing values, including into <see cref="ValueType"/> and <see cref="Enum"/>, where applicable. When boxing, the "most default" type
		/// will be used (<see cref="long"/> for integer, <see cref="double"/> for number, <see cref="Vector4"/> for vector. Type declaration userdatas will box into
		/// <see cref="Type"/> if the type parameter is <see cref="object"/>, or <see cref="RuntimeTypeHandle"/> if the type parameter is <see cref="ValueType"/>. 
		/// Note that numbers/integers stored in Luau cannot be <em>cast into and boxed</em> as <see cref="Enum"/> itself, as <see cref="Enum"/> requires a type 
		/// to be attached to it to function. However, casting numbers/integers to enums with a concrete type <em>is</em> supported).
		/// <para/>
		/// The standard numeric types of Luau are <see cref="long"/> and <see cref="double"/>. These will never overflow, and are considered the "safe" options for
		/// numeric conversions. For convenience, non-boxed enum types can be converted into integer values as well.
		/// </summary>
		/// <typeparam name="T"></typeparam>
		/// <param name="parameterName">The name of the parameter this is from, for the error message.</param>
		/// <param name="index">The index of the object to read on the Luau stack.</param>
		/// <param name="result">The resulting object or value that was read. This should be a reference to an existing value, wherein the existing value is the default value.</param>
		/// <param name="checkedArithmetic">If <see langword="true"/>, conversions to integer types are checked and will raise <see cref="OverflowException"/>.</param>
		/// <param name="allowNil">If <see langword="true"/>, <see langword="nil"/> is considered an acceptable return value and is returned as <see langword="default"/>.</param>
		/// <param name="errorFormatType">The error message format for when the type mismatches. <c>{0}</c> is the name of the parameter. <c>{1}</c> is the name of the expected type (<typeparamref name="T"/>'s name). <c>{2}</c> is the name of the Luau type stored, using <see cref="RichTypeNameOf(int)"/>.</param>
		/// <param name="errorFormatOverflow">The error message format for when an integer overflow occurs. <c>{0}</c> is the name of the parameter. <c>{1}</c> is the numeric literal that was stored. <c>{2}</c> is the C# type that it tried to be stored within.</param>
		/// <returns></returns>
		/// <exception cref="OverflowException">If <paramref name="checkedArithmetic"/> is <see langword="true"/> and <typeparamref name="T"/> is an integer type that is unable to represent what is stored in Luau.</exception>
		public LuauType ToObjectOrLuauError<T>(string parameterName, int index, ref T? result, bool checkedArithmetic = true, bool allowNil = true, string errorFormatType = "Invalid type for parameter '{0}' (expected {1}, got {2}).", string errorFormatOverflow = "Value for parameter '{0}' is out of range ({1} cannot be stored in a value of type {2}).") {
			try {
				LuauType? lType = TryToObject(index, out result, checkedArithmetic);
				if (lType == null || (!allowNil && lType is LuauType.Nil or LuauType.None)) {
					throw EError(string.Format(errorFormatType, parameterName, typeof(T).Name, RichTypeNameOf(index)));
				}
				return lType.Value;
			} catch (OverflowException) {
				if (TypeOf(index) == LuauType.Integer) {
					throw EError(string.Format(errorFormatOverflow, parameterName, ToIntegerExplicit(index), typeof(T).Name));
				} else if (TypeOf(index) == LuauType.Number) {
					throw EError(string.Format(errorFormatOverflow, parameterName, ToNumberExplicit(index).ToString("R"), typeof(T).Name));
				} else {
					throw EError(string.Format(errorFormatOverflow, parameterName, ToStringRich(index, true), typeof(T).Name));
				}
			}
		}

		/// <summary>
		/// <strong>Note:</strong> This variation of the method is intended for reading parameters. Additionally, <strong>this does not work the same
		/// as the generic version, and <em>WILL NOT HANDLE DEFAULT PARAMETER VALUES PROPERLY.</em></strong>
		/// <para/>
		/// Reads the value at the provided <paramref name="index"/> on the Luau stack as an object reference or struct.
		/// This returns the <see cref="LuauType"/> of the value that was read, or causes this state to error if the value could not be read
		/// specifically due to a type mismatch (i.e. the value on the Luau stack could not be interpreted as an instance of <paramref name="type"/>,
		/// or the type was userdata but it could not be cast into an instance of <paramref name="type"/>; note that <c>nil</c> is <em>not</em> considered
		/// invalid, and returns <see cref="LuauType.Nil"/> or <see cref="LuauType.None"/> depending on why the value was nil).
		/// <para/>
		/// In addition to managed objects and unmanaged memory stored as <c>userdata</c>, this also supports all primitive types
		/// (<see cref="bool"/>, <see cref="sbyte"/>, <see cref="byte"/>, <see cref="short"/>, <see cref="ushort"/>, <see cref="int"/>, <see cref="uint"/>,
		/// <see cref="long"/>, <see cref="ulong"/>, <see cref="ssize_t"/>, <see cref="size_t"/>, <see cref="char"/>, <see cref="float"/>, and <see cref="double"/>),
		/// <see cref="byte"/>[], <see cref="Type"/>, <see cref="RuntimeTypeHandle"/>, Vector types (<see cref="Vector2"/>, <see cref="Vector3"/>, <see cref="Vector4"/>, 
		/// <see cref="Vector128{T}"/> of <see cref="float"/>), <see cref="Quaternion"/>, <see cref="Plane"/>, <see cref="string"/>, <see cref="Godot.StringName"/>, 
		/// <see cref="Half"/>, <see cref="decimal"/>, the intermediary types provided by this library (<see cref="StrongFunctionReference"/>, 
		/// <see cref="StrongTableReference"/> (and <see cref="IEnumerable{T}"/> of <see cref="ReadOnlySpan{T}"/> of <see cref="object"/>, which it implements), 
		/// <see cref="StrongUserdataReference"/>, <see cref="LuauState"/>, <see cref="EventHandle"/>, and <see cref="EventConnection"/>). 
		/// <para/>
		/// This also supports boxing values, including into <see cref="ValueType"/> and <see cref="Enum"/>, where applicable. When boxing, the "most default" type
		/// will be used (<see cref="long"/> for integer, <see cref="double"/> for number, <see cref="Vector4"/> for vector. Type declaration userdatas will box into
		/// <see cref="Type"/> if the type parameter is <see cref="object"/>, or <see cref="RuntimeTypeHandle"/> if the type parameter is <see cref="ValueType"/>. 
		/// Note that numbers/integers stored in Luau cannot be <em>cast into and boxed</em> as <see cref="Enum"/> itself, as <see cref="Enum"/> requires a type 
		/// to be attached to it to function. However, casting numbers/integers to enums with a concrete type <em>is</em> supported).
		/// <para/>
		/// The standard numeric types of Luau are <see cref="long"/> and <see cref="double"/>. These will never overflow, and are considered the "safe" options for
		/// numeric conversions. For convenience, non-boxed enum types can be converted into integer values as well.
		/// </summary>
		/// <param name="parameterName">The name of the parameter or value being read into.</param>
		/// <param name="index">The index of the object to read on the Luau stack.</param>
		/// <param name="type">The type to read the object as.</param>
		/// <param name="result">The resulting object or value that was read.</param>
		/// <param name="checkedArithmetic">If <see langword="true"/>, conversions to integer types are checked and will raise <see cref="OverflowException"/>.</param>
		/// <param name="allowNil">If <see langword="true"/>, <see langword="nil"/> is considered an acceptable return value and is returned as <see langword="default"/>.</param>
		/// <param name="errorFormatType">The error message format for when the type mismatches. <c>{0}</c> is the name of the parameter. <c>{1}</c> is the name of the expected type (<paramref name="type"/>'s name). <c>{2}</c> is the name of the Luau type stored, using <see cref="RichTypeNameOf(int)"/>.</param>
		/// <param name="errorFormatOverflow">The error message format for when an integer overflow occurs. <c>{0}</c> is the name of the parameter. <c>{1}</c> is the numeric literal that was stored. <c>{2}</c> is the C# type that it tried to be stored within.</param>
		/// <returns></returns>
		/// <exception cref="OverflowException">If <paramref name="checkedArithmetic"/> is <see langword="true"/> and <paramref name="type"/> is an integer type that is unable to represent what is stored in Luau.</exception>
		public LuauType ToObjectOrLuauError(string parameterName, int index, Type type, out object? result, bool checkedArithmetic = true, bool allowNil = true, string errorFormatType = "Invalid type for parameter '{0}' (expected {1}, got {2}).", string errorFormatOverflow = "Value for parameter '{0}' is out of range ({1} cannot be stored in a value of type {2}).") {
			try {
				LuauType? lType = TryToObject(index, type, out result, checkedArithmetic);
				if (lType == null || (!allowNil && lType is LuauType.Nil or LuauType.None)) {
					throw EError(string.Format(errorFormatType, parameterName, type.Name, RichTypeNameOf(index)));
				}
				return lType.Value;
			} catch (OverflowException) {
				if (TypeOf(index) == LuauType.Integer) {
					throw EError(string.Format(errorFormatOverflow, parameterName, ToIntegerExplicit(index), type.Name));
				} else if (TypeOf(index) == LuauType.Number) {
					throw EError(string.Format(errorFormatOverflow, parameterName, ToNumberExplicit(index).ToString("R"), type.Name));
				} else {
					throw EError(string.Format(errorFormatOverflow, parameterName, ToStringRich(index, true), type.Name));
				}
			}
		}

		/// <summary>
		/// Reads the value at the provided <paramref name="index"/> on the Luau stack as an object reference or struct.
		/// This returns the <see cref="LuauType"/> of the value that was read, or <see langword="null"/> if the value could not be read
		/// specifically due to a type mismatch (i.e. the value on the Luau stack could not be interpreted as an instance of <typeparamref name="T"/>,
		/// or the type was userdata but it could not be cast into an instance of <typeparamref name="T"/>; note that <c>nil</c> is <em>not</em> considered
		/// invalid, and returns <see cref="LuauType.Nil"/> or <see cref="LuauType.None"/> depending on why the value was nil).
		/// <para/>
		/// In addition to managed objects and unmanaged memory stored as <c>userdata</c>, this also supports all primitive types
		/// (<see cref="bool"/>, <see cref="sbyte"/>, <see cref="byte"/>, <see cref="short"/>, <see cref="ushort"/>, <see cref="int"/>, <see cref="uint"/>,
		/// <see cref="long"/>, <see cref="ulong"/>, <see cref="ssize_t"/>, <see cref="size_t"/>, <see cref="char"/>, <see cref="float"/>, and <see cref="double"/>),
		/// <see cref="byte"/>[], <see cref="Type"/>, <see cref="RuntimeTypeHandle"/>, Vector types (<see cref="Vector2"/>, <see cref="Vector3"/>, <see cref="Vector4"/>, 
		/// <see cref="Vector128{T}"/> of <see cref="float"/>), <see cref="Quaternion"/>, <see cref="Plane"/>, <see cref="string"/>, <see cref="Godot.StringName"/>, 
		/// <see cref="Half"/>, <see cref="decimal"/>, the intermediary types provided by this library (<see cref="StrongFunctionReference"/>, 
		/// <see cref="StrongTableReference"/> (and <see cref="IEnumerable{T}"/> of <see cref="ReadOnlySpan{T}"/> of <see cref="object"/>, which it implements), 
		/// <see cref="StrongUserdataReference"/>, <see cref="LuauState"/>, <see cref="EventHandle"/>, and <see cref="EventConnection"/>). 
		/// <para/>
		/// This also supports boxing values, including into <see cref="ValueType"/> and <see cref="Enum"/>, where applicable. When boxing, the "most default" type
		/// will be used (<see cref="long"/> for integer, <see cref="double"/> for number, <see cref="Vector4"/> for vector. Type declaration userdatas will box into
		/// <see cref="Type"/> if the type parameter is <see cref="object"/>, or <see cref="RuntimeTypeHandle"/> if the type parameter is <see cref="ValueType"/>. 
		/// Note that numbers/integers stored in Luau cannot be <em>cast into and boxed</em> as <see cref="Enum"/> itself, as <see cref="Enum"/> requires a type 
		/// to be attached to it to function. However, casting numbers/integers to enums with a concrete type <em>is</em> supported).
		/// <para/>
		/// The standard numeric types of Luau are <see cref="long"/> and <see cref="double"/>. These will never overflow, and are considered the "safe" options for
		/// numeric conversions. For convenience, non-boxed enum types can be converted into integer values as well.
		/// </summary>
		/// <typeparam name="T"></typeparam>
		/// <param name="index">The index of the object to read on the Luau stack.</param>
		/// <param name="result">The resulting object or value that was read.</param>
		/// <param name="checkedArithmetic">If <see langword="true"/>, conversions to integer types are checked and will raise <see cref="OverflowException"/>.</param>
		/// <returns></returns>
		/// <exception cref="OverflowException">If <paramref name="checkedArithmetic"/> is <see langword="true"/> and <typeparamref name="T"/> is an integer type that is unable to represent what is stored in Luau.</exception>
		public LuauType? TryToObject<T>(int index, out T? result, bool checkedArithmetic = true) {
			if (ValueTupleAccessor.IsValueTupleType(typeof(T))) throw new NotSupportedException($"ValueTuple types cannot be used in this method. Use {nameof(TryToManyObjectsTuple)}");
			if (IsNonBufferArray(typeof(T))) throw new NotSupportedException($"Array types cannot be used in this method, except for byte[] to read Buffer values. Use {nameof(TryToManyObjectsArray)} to read the values, or read as {nameof(StrongTableReference)} instead.");

			lock (_stateLock) {
				// C#: The primitive types are Boolean, Byte, SByte, Int16, UInt16, Int32, UInt32, Int64, UInt64, IntPtr, UIntPtr, Char, Double, and Single.

				LuauType storedType = TypeOf(index);
				result = default;
				if (storedType is LuauType.Nil or LuauType.None) {
					return storedType;

				} else if (storedType == LuauType.Boolean) {
					if (typeof(T) == typeof(bool)) {
						result = UnmanagedHacks.As<bool, T>(ToBooleanImplicit(index));
						return storedType;
#if ENABLE_GODOT_TYPES
					} else if (typeof(T) == typeof(Godot.Variant)) {
						Godot.Variant varResult = ToBooleanImplicit(index);
						result = Unsafe.As<Godot.Variant, T>(ref varResult);
#endif
					} else if (typeof(T) == typeof(object) || typeof(T) == typeof(ValueType)) {
						result = UnmanagedHacks.ObjectAs<T>(ToBooleanImplicit(index));
						return storedType;
					}

				} else if (storedType == LuauType.String) {
					if (typeof(T) == typeof(string) || typeof(T) == typeof(object)) {
						result = UnmanagedHacks.ObjectAs<T>(ToStringImplicit(index)!);
						return storedType;
#if ENABLE_GODOT_TYPES
					} else if (typeof(T) == typeof(Godot.Variant)) {
						Godot.Variant varResult = ToStringImplicit(index)!;
						result = Unsafe.As<Godot.Variant, T>(ref varResult);
					} else if (typeof(T) == typeof(Godot.StringName)) {
						result = UnmanagedHacks.ObjectAs<T>((Godot.StringName)ToStringImplicit(index)!);
						return storedType;
#endif
					}

				} else if (storedType is LuauType.Number or LuauType.Integer) {
					if (typeof(T) == typeof(sbyte)) {
						long realValue = ToIntegerImplicit(index);
						sbyte desiredValue;
						if (checkedArithmetic) {
							desiredValue = checked((sbyte)realValue);
						} else {
							desiredValue = unchecked((sbyte)realValue);
						}
						result = Unsafe.As<sbyte, T>(ref desiredValue);
						return storedType;

					} else if (typeof(T) == typeof(byte)) {
						long realValue = ToIntegerImplicit(index);
						byte desiredValue;
						if (checkedArithmetic) {
							desiredValue = checked((byte)realValue);
						} else {
							desiredValue = unchecked((byte)realValue);
						}
						result = Unsafe.As<byte, T>(ref desiredValue);
						return storedType;

					} else if (typeof(T) == typeof(short)) {
						long realValue = ToIntegerImplicit(index);
						short desiredValue;
						if (checkedArithmetic) {
							desiredValue = checked((short)realValue);
						} else {
							desiredValue = unchecked((short)realValue);
						}
						result = Unsafe.As<short, T>(ref desiredValue);
						return storedType;

					} else if (typeof(T) == typeof(ushort)) {
						long realValue = ToIntegerImplicit(index);
						ushort desiredValue;
						if (checkedArithmetic) {
							desiredValue = checked((ushort)realValue);
						} else {
							desiredValue = unchecked((ushort)realValue);
						}
						result = Unsafe.As<ushort, T>(ref desiredValue);
						return storedType;

					} else if (typeof(T) == typeof(int)) {
						long realValue = ToIntegerImplicit(index);
						int desiredValue;
						if (checkedArithmetic) {
							desiredValue = checked((int)realValue);
						} else {
							desiredValue = unchecked((int)realValue);
						}
						result = Unsafe.As<int, T>(ref desiredValue);
						return storedType;

					} else if (typeof(T) == typeof(uint)) {
						long realValue = ToIntegerImplicit(index);
						uint desiredValue;
						if (checkedArithmetic) {
							desiredValue = checked((uint)realValue);
						} else {
							desiredValue = unchecked((uint)realValue);
						}
						result = Unsafe.As<uint, T>(ref desiredValue);
						return storedType;

					} else if (typeof(T) == typeof(long)) {
						// Nothing special here.
						result = UnmanagedHacks.As<long, T>(ToIntegerImplicit(index));
						return storedType;

					} else if (typeof(T) == typeof(ulong)) {
						long realValue = ToIntegerImplicit(index);
						ulong desiredValue;
						if (checkedArithmetic) {
							desiredValue = checked((ulong)realValue);
						} else {
							desiredValue = unchecked((ulong)realValue);
						}
						result = Unsafe.As<ulong, T>(ref desiredValue);
						return storedType;

					} else if (typeof(T) == typeof(ssize_t)) {
						long realValue = ToIntegerImplicit(index);
						ssize_t desiredValue;
						if (checkedArithmetic) {
							desiredValue = checked((ssize_t)realValue);
						} else {
							desiredValue = unchecked((ssize_t)realValue);
						}
						result = Unsafe.As<ssize_t, T>(ref desiredValue);
						return storedType;

					} else if (typeof(T) == typeof(size_t)) {
						long realValue = ToIntegerImplicit(index);
						size_t desiredValue;
						if (checkedArithmetic) {
							desiredValue = checked((size_t)realValue);
						} else {
							desiredValue = unchecked((size_t)realValue);
						}
						result = Unsafe.As<size_t, T>(ref desiredValue);
						return storedType;

					} else if (typeof(T) == typeof(Half)) {
						result = UnmanagedHacks.As<Half, T>((Half)ToNumberImplicit(index));
						return storedType;

					} else if (typeof(T) == typeof(float)) {
						result = UnmanagedHacks.As<float, T>((float)ToNumberImplicit(index));
						return storedType;

					} else if (typeof(T) == typeof(double)) {
						result = UnmanagedHacks.As<double, T>(ToNumberImplicit(index));
						return storedType;

					} else if (typeof(T) == typeof(decimal)) {
						if (storedType == LuauType.Integer) {
							// If it's an integer, we should prefer that, since double cannot cleanly represent integers near the 64 bit limit.
							result = UnmanagedHacks.As<decimal, T>((decimal)ToIntegerExplicit(index));
							return storedType;
						} else {
							result = UnmanagedHacks.As<decimal, T>((decimal)ToNumberImplicit(index));
							return storedType;
						}

					} else if (typeof(T) == typeof(char)) {
						long realValue = ToIntegerImplicit(index);
						char desiredValue;
						if (checkedArithmetic) {
							desiredValue = checked((char)realValue);
						} else {
							desiredValue = unchecked((char)realValue);
						}
						result = Unsafe.As<char, T>(ref desiredValue);
						return storedType;

					} else if (typeof(T).IsEnum) {
						result = UnmanagedHacks.ObjectAs<T>(Enum.ToObject(typeof(T), ToIntegerImplicit(index)));
						return storedType;

#if ENABLE_GODOT_TYPES
					} else if (typeof(T) == typeof(Godot.Variant)) {
						Godot.Variant varResult;
						if (storedType == LuauType.Number) {
							varResult = ToNumberExplicit(index);
						} else {
							varResult = ToIntegerExplicit(index);
						}
						result = Unsafe.As<Godot.Variant, T>(ref varResult);
						return storedType;
#endif
					} else if (typeof(T) == typeof(object) || typeof(T) == typeof(ValueType)) {
						if (storedType == LuauType.Number) {
							result = UnmanagedHacks.ObjectAs<T>(ToNumberExplicit(index));
						} else {
							result = UnmanagedHacks.ObjectAs<T>(ToIntegerExplicit(index));
						}
						return storedType;
					}

				} else if (storedType == LuauType.Vector) {
					if (typeof(T) == typeof(Vector4)) {
						result = UnmanagedHacks.As<Vector4, T>(ToVector(index));
						return storedType;

					} else if (typeof(T) == typeof(Vector3)) {
						Vector3 value = ToVector(index).AsVector3();
						result = Unsafe.As<Vector3, T>(ref value);
						return storedType;

					} else if (typeof(T) == typeof(Vector2)) {
						Vector2 value = ToVector(index).AsVector2();
						result = Unsafe.As<Vector2, T>(ref value);
						return storedType;

					} else if (typeof(T) == typeof(Vector128<float>)) {
						Vector128<float> value = ToVector(index).AsVector128();
						result = Unsafe.As<Vector128<float>, T>(ref value);
						return storedType;

					} else if (typeof(T) == typeof(Quaternion)) {
						Quaternion value = ToVector(index).AsQuaternion();
						result = Unsafe.As<Quaternion, T>(ref value);
						return storedType;

					} else if (typeof(T) == typeof(Plane)) {
						Plane value = ToVector(index).AsPlane();
						result = Unsafe.As<Plane, T>(ref value);
						return storedType;

#if ENABLE_GODOT_TYPES
					} else if (typeof(T) == typeof(Godot.Variant)) {
						Godot.Variant varResult = ToVector(index);
						result = Unsafe.As<Godot.Variant, T>(ref varResult);
						return storedType;
#endif
					} else if (typeof(T) == typeof(object) || typeof(T) == typeof(ValueType)) {
						result = UnmanagedHacks.ObjectAs<T>(ToVector(index));
						return storedType;
					}

				} else if (storedType == LuauType.Buffer) {
					if (typeof(T) == typeof(byte[]) || typeof(T) == typeof(IEnumerable<byte>) || typeof(T) == typeof(object)) {
						result = UnmanagedHacks.ObjectAs<T>(ToBuffer(index));
						return storedType;
					} else if (typeof(T) == typeof(ImmutableArray<byte>)) {
						result = UnmanagedHacks.ObjectAs<T>(ToBuffer(index).ToImmutableArray());
						return storedType;
#if ENABLE_GODOT_TYPES
					} else if (typeof(T) == typeof(Godot.Variant)) {
						Godot.Variant varResult = ToBuffer(index)!;
						result = Unsafe.As<Godot.Variant, T>(ref varResult);
						return storedType;
#endif
					}

				} else if (storedType == LuauType.Table) {
					if (typeof(T) == typeof(StrongTableReference) || typeof(T) == typeof(IEnumerable<ReadOnlySpan<object?>>) || typeof(T) == typeof(object)) {
						result = UnmanagedHacks.ObjectAs<T>(new StrongTableReference(this, index));
						return storedType;
					}

				} else if (storedType == LuauType.Function) {
					bool isDelegateImpl = typeof(T).IsDelegateImplementation;
					if (typeof(T) == typeof(StrongFunctionReference) || typeof(T) == typeof(object) || isDelegateImpl) {
						StrongFunctionReference handle = new StrongFunctionReference(this, index);
						if (isDelegateImpl) {
							result = UnmanagedHacks.ObjectAs<T>(handle.CreateDelegate(typeof(T)));
						} else {
							result = UnmanagedHacks.ObjectAs<T>(handle);
						}
						return storedType;
					}

				} else if (storedType == LuauType.Userdata) {
					if (typeof(T) == typeof(StrongUserdataReference)) {
						StrongUserdataReference handle = new StrongUserdataReference(this, index);
						result = UnmanagedHacks.ObjectAs<T>(handle);
						return storedType;
					}

					int tag = GetUserdataTag(index);
					if (ObjLen(index) == sizeof(UserdataHandle)) {
						if (tag == LuauTypeStorage.USERDATA_TAG_CSHARP_INSTANCE) {
							UserdataHandle* udHandle = (UserdataHandle*)ToUserdata(index);
							UserdataType type = udHandle->type;

							if (type == UserdataType.GCHandle) {
								GCHandle gcHandle = GCHandle.FromIntPtr(udHandle->value);
								if (gcHandle.IsAllocated && gcHandle.Target is T instance) {
									result = instance;
									return storedType;
								} else if (!gcHandle.IsAllocated) {
									Debugger.Break();
#if ENABLE_GODOT_TYPES
								} else if (typeof(T) == typeof(Godot.Variant) && gcHandle.Target is Godot.GodotObject gdo) {
									Godot.Variant var = (Godot.Variant)gdo;
									result = Unsafe.As<Godot.Variant, T>(ref var);
									return storedType;
#endif
								}

							} else {
#pragma warning disable CS8500
								bool wantsBox = RuntimeHelpers.IsReferenceOrContainsReferences<T>();
								// Use this condition to also check if the type is actually unmanaged.
								// If T is managed, it's impossible for it to be stored in a (Tiny)UnmanagedMemory handle.
								// The only exception to this is if T is object, ValueType, or Enum. In such a case, we must box the value first.

								Type? csType = udHandle->StoredType?.CSharpType;
								if (csType != null) {
									int sizeStored = UnmanagedHacks.SizeOf(csType);
									if (wantsBox) {
										// If we want it boxed, we can't rely on the size of T to sanity check.
										if (typeof(T) == typeof(Enum) || typeof(T) == typeof(ValueType) || typeof(T) == typeof(object)) {
											if (csType.IsEnum) {
												// Enum.ToObject will box it for us, and it accepts any integer, even if it's not the enum's underlying type.
												// Also, Enum can be cast to ValueType, which can be cast to object. So this always works.
												result = (T)Enum.ToObject(csType, (ulong)udHandle->value);
												return storedType;
											} else if (typeof(T) != typeof(Enum)) {
												// In this case, we have a struct. We can represent it as object or ValueType, but not as Enum.
												void* srcAddress = type == UserdataType.TinyUnmanagedMemory ? &udHandle->value : udHandle->valuePtr;
												ReadOnlySpan<byte> safeView = new ReadOnlySpan<byte>(srcAddress, sizeStored);
												result = (T)UnmanagedHacks.Read(csType, safeView);
												return storedType;
											}
#if ENABLE_GODOT_TYPES
										} else if (typeof(T) == typeof(Godot.Variant) && csType.IsEnum) {
											// In this case we can actually convert the enum to an integer since Variants also store enums by integer.
											// In particular they discard type information.
											Godot.Variant var = (Godot.Variant)udHandle->value;
											result = Unsafe.As<Godot.Variant, T>(ref var);
											return storedType;
#endif
										}
										// Other types can't be supported here.
									} else {
										// If we are doing pointer resolution we need to compare the sizes of the values.
										int sizeT = sizeof(T);
										if (sizeStored == sizeT) {
											void* srcAddress = type == UserdataType.TinyUnmanagedMemory ? &udHandle->value : udHandle->valuePtr;
											result = *(T*)srcAddress;
											return storedType;
										}
									}
								}
#pragma warning restore CS8500
							}

						} else if (tag == LuauTypeStorage.USERDATA_TAG_TYPE_WRAPPER) {
							UserdataHandle* udHandle = (UserdataHandle*)ToUserdata(index);
							UserdataType udType = udHandle->type;
							if (udType == UserdataType.GCHandle) {
								GCHandle gcHandle = GCHandle.FromIntPtr(udHandle->value);
								if (gcHandle.IsAllocated && gcHandle.Target is TypeWrapper referencedType) {
									if (typeof(T) == typeof(object) || typeof(T) == typeof(TypeWrapper)) {
										result = UnmanagedHacks.ObjectAs<T>(referencedType);
										return storedType;
									} else if (typeof(T) == typeof(RuntimeTypeHandle)) {
										result = UnmanagedHacks.As<RuntimeTypeHandle, T>(referencedType.CSharpType.TypeHandle);
										return storedType;
									} else if (typeof(T).IsAssignableTo(typeof(Type))) {
										result = UnmanagedHacks.ObjectAs<T>(referencedType.CSharpType);
										return storedType;
									}
								} else {
									Debugger.Break();
								}
							} else {
								Debugger.Break();
							}
						}
					}

				} else if (storedType == LuauType.LightUserdata) {
					if (typeof(T) == typeof(StrongUserdataReference)) {
						StrongUserdataReference handle = new StrongUserdataReference(this, index);
						result = (T)(object)handle;
						return storedType;
					}
				}
				if (typeof(T) != typeof(object)) {
					foreach (MemberAccessMarshal marshal in MemberAccessMarshals) {
						if (marshal.TryCustomConvertLuauValue(this, index, out result)) {
							return storedType;
						}
					}
				}
				result = default;
				return null;
			}
		}

		/// <inheritdoc cref="TryToObject{T}"/>
		/// <param name="type">The type to convert to.</param>
		/// <param name="index">The index of the object to read on the Luau stack.</param>
		/// <param name="result">The resulting object that was read.</param>
		/// <param name="checkedArithmetic">If <see langword="true"/>, conversions to integer types are checked and will raise <see cref="OverflowException"/>.</param>
		public LuauType? TryToObject(int index, Type type, out object? result, bool checkedArithmetic = true) {
			if (ValueTupleAccessor.IsValueTupleType(type)) throw new NotSupportedException($"ValueTuple types cannot be used in this method. Use {nameof(TryToManyObjectsTuple)}");
			if (IsNonBufferArray(type)) throw new NotSupportedException($"Array types cannot be used in this method, except for byte[] to read Buffer values. Use {nameof(TryToManyObjectsArray)} to read the values, or read as {nameof(StrongTableReference)} instead.");

			lock (_stateLock) {
				// C#: The primitive types are Boolean, Byte, SByte, Int16, UInt16, Int32, UInt32, Int64, UInt64, IntPtr, UIntPtr, Char, Double, and Single.

				LuauType storedType = TypeOf(index);
				result = default;
				if (storedType is LuauType.Nil or LuauType.None) {
					return storedType;

				} else if (storedType == LuauType.Boolean) {
					if (type == typeof(bool) || type == typeof(object)) {
						result = ToBooleanImplicit(index); // Optimization by using implicit
						return storedType;
					}

				} else if (storedType == LuauType.String) {
					if (type == typeof(string) || type == typeof(object)) {
						result = ToStringImplicit(index)!; // Optimization by using implicit
						return storedType;
#if ENABLE_GODOT_TYPES
					} else if (type == typeof(Godot.Variant)) {
						result = (Godot.Variant)ToStringImplicit(index)!;
						return storedType;

					} else if (type == typeof(Godot.StringName)) {
						result = (Godot.StringName)ToStringImplicit(index)!;
						return storedType;
#endif
					}

				} else if (storedType is LuauType.Number or LuauType.Integer) {
					if (type == typeof(sbyte)) {
						long realValue = ToIntegerImplicit(index);
						sbyte desiredValue;
						if (checkedArithmetic) {
							desiredValue = checked((sbyte)realValue);
						} else {
							desiredValue = unchecked((sbyte)realValue);
						}
						result = desiredValue;
						return storedType;

					} else if (type == typeof(byte)) {
						long realValue = ToIntegerImplicit(index);
						byte desiredValue;
						if (checkedArithmetic) {
							desiredValue = checked((byte)realValue);
						} else {
							desiredValue = unchecked((byte)realValue);
						}
						result = desiredValue;
						return storedType;

					} else if (type == typeof(short)) {
						long realValue = ToIntegerImplicit(index);
						short desiredValue;
						if (checkedArithmetic) {
							desiredValue = checked((short)realValue);
						} else {
							desiredValue = unchecked((short)realValue);
						}
						result = desiredValue;
						return storedType;

					} else if (type == typeof(ushort)) {
						long realValue = ToIntegerImplicit(index);
						ushort desiredValue;
						if (checkedArithmetic) {
							desiredValue = checked((ushort)realValue);
						} else {
							desiredValue = unchecked((ushort)realValue);
						}
						result = desiredValue;
						return storedType;

					} else if (type == typeof(int)) {
						long realValue = ToIntegerImplicit(index);
						int desiredValue;
						if (checkedArithmetic) {
							desiredValue = checked((int)realValue);
						} else {
							desiredValue = unchecked((int)realValue);
						}
						result = desiredValue;
						return storedType;

					} else if (type == typeof(uint)) {
						long realValue = ToIntegerImplicit(index);
						uint desiredValue;
						if (checkedArithmetic) {
							desiredValue = checked((uint)realValue);
						} else {
							desiredValue = unchecked((uint)realValue);
						}
						result = desiredValue;
						return storedType;

					} else if (type == typeof(long)) {
						// Nothing special here.
						result = ToIntegerImplicit(index);
						return storedType;

					} else if (type == typeof(ulong)) {
						long realValue = ToIntegerImplicit(index);
						ulong desiredValue;
						if (checkedArithmetic) {
							desiredValue = checked((ulong)realValue);
						} else {
							desiredValue = unchecked((ulong)realValue);
						}
						result = desiredValue;
						return storedType;

					} else if (type == typeof(ssize_t)) {
						long realValue = ToIntegerImplicit(index);
						ssize_t desiredValue;
						if (checkedArithmetic) {
							desiredValue = checked((ssize_t)realValue);
						} else {
							desiredValue = unchecked((ssize_t)realValue);
						}
						result = desiredValue;
						return storedType;

					} else if (type == typeof(size_t)) {
						long realValue = ToIntegerImplicit(index);
						size_t desiredValue;
						if (checkedArithmetic) {
							desiredValue = checked((size_t)realValue);
						} else {
							desiredValue = unchecked((size_t)realValue);
						}
						result = desiredValue;
						return storedType;

					} else if (type == typeof(Half)) {
						result = (Half)ToNumberImplicit(index);
						return storedType;

					} else if (type == typeof(float)) {
						result = (float)ToNumberImplicit(index);
						return storedType;

					} else if (type == typeof(double)) {
						result = ToNumberImplicit(index);
						return storedType;

					} else if (type == typeof(decimal)) {
						if (storedType == LuauType.Integer) {
							// If we store an integer, prefer it, because double falls apart after 2^53, and integer goes up to 2^64.
							result = (decimal)ToIntegerExplicit(index);
							return storedType;
						} else {
							result = (decimal)ToNumberExplicit(index);
							return storedType;
						}

					} else if (type == typeof(char)) {
						long realValue = ToIntegerImplicit(index);
						char desiredValue;
						if (checkedArithmetic) {
							desiredValue = checked((char)realValue);
						} else {
							desiredValue = unchecked((char)realValue);
						}
						result = desiredValue;
						return storedType;

					} else if (type.IsEnum) {
						result = Enum.ToObject(type, ToIntegerImplicit(index));
						return storedType;

					} else if (type == typeof(object) || type == typeof(ValueType)) {
						if (storedType == LuauType.Number) {
							result = ToNumberExplicit(index);
						} else {
							result = ToIntegerExplicit(index);
						}
						return storedType;
#if ENABLE_GODOT_TYPES
					} else if (type == typeof(Godot.Variant)) {
						if (storedType == LuauType.Number) {
							result = (Godot.Variant)ToNumberExplicit(index);
						} else {
							result = (Godot.Variant)ToIntegerExplicit(index);
						}
						return storedType;
#endif
					}

				} else if (storedType == LuauType.Vector) {
					if (type == typeof(Vector4)) {
						result = ToVector(index);
						return storedType;

					} else if (type == typeof(Vector3)) {
						result = ToVector(index).AsVector3();
						return storedType;

					} else if (type == typeof(Vector2)) {
						result = ToVector(index).AsVector2();
						return storedType;

					} else if (type == typeof(Vector128<float>)) {
						result = ToVector(index).AsVector128();
						return storedType;

					} else if (type == typeof(Quaternion)) {
						result = ToVector(index).AsQuaternion();
						return storedType;

					} else if (type == typeof(Plane)) {
						result = ToVector(index).AsPlane();
						return storedType;

					} else if (type == typeof(object) || type == typeof(ValueType)) {
						result = ToVector(index);
						return storedType;
#if ENABLE_GODOT_TYPES
					} else if (type == typeof(Godot.Variant)) {
						result = (Godot.Variant)ToVector(index);
						return storedType;
#endif
					}

				} else if (storedType == LuauType.Buffer) {
					if (type == typeof(byte[]) || type == typeof(IEnumerable<byte>) || type == typeof(object)) {
						result = ToBuffer(index);
						return storedType;
					} else if (type == typeof(ImmutableArray<byte>)) {
						result = ToBuffer(index).ToImmutableArray();
						return storedType;
#if ENABLE_GODOT_TYPES
					} else if (type == typeof(Godot.Variant)) {
						result = (Godot.Variant)ToBuffer(index)!;
						return storedType;
#endif
					}

				} else if (storedType == LuauType.Table) {
					if (type == typeof(StrongTableReference) || type == typeof(IEnumerable<ReadOnlySpan<object?>>) || type == typeof(object)) {
						result = new StrongTableReference(this, index);
						return storedType;
					}

				} else if (storedType == LuauType.Function) {
					bool isDelegateImpl = type.IsDelegateImplementation;
					if (type == typeof(StrongFunctionReference) || type == typeof(object) || isDelegateImpl) {
						StrongFunctionReference function = new StrongFunctionReference(this, index);
						if (isDelegateImpl) {
							result = function.CreateDelegate(type);
						} else {
							result = function;
						}
						return storedType;
					}

				} else if (storedType == LuauType.Userdata) {
					if (type == typeof(StrongUserdataReference)) {
						result = new StrongUserdataReference(this, index);
						return storedType;
					}

					int tag = GetUserdataTag(index);
					if (ObjLen(index) == sizeof(UserdataHandle)) {
						if (tag == LuauTypeStorage.USERDATA_TAG_CSHARP_INSTANCE) {
							UserdataHandle* udHandle = (UserdataHandle*)ToUserdata(index);
							UserdataType udType = udHandle->type;

							if (udType == UserdataType.GCHandle) {
								GCHandle gcHandle = GCHandle.FromIntPtr(udHandle->value);
								if (gcHandle.IsAllocated) {
									result = gcHandle.Target;
									return storedType;
								} else {
									Debugger.Break();
								}

							} else {
								Type? csType = udHandle->StoredType?.CSharpType;
								if (csType != null) {
									int sizeStored = UnmanagedHacks.SizeOf(csType);
									// If we want it boxed, we can't rely on the size of T to sanity check.
									if (type == typeof(Enum) || type == typeof(ValueType) || type == typeof(object)) {
										if (csType.IsEnum) {
											// Enum.ToObject will box it for us, and it accepts any integer, even if it's not the enum's underlying type.
											// Also, Enum can be cast to ValueType, which can be cast to object. So this always works.
											result = Enum.ToObject(csType, (ulong)udHandle->value);
											return storedType;
										} else if (type != typeof(Enum)) {
											// In this case, we have a struct. We can represent it as object or ValueType, but not as Enum.
											void* srcAddress = udType == UserdataType.TinyUnmanagedMemory ? &udHandle->value : udHandle->valuePtr;
											ReadOnlySpan<byte> safeView = new ReadOnlySpan<byte>(srcAddress, sizeStored);
											result = UnmanagedHacks.Read(csType, safeView);
											return storedType;
										}
#if ENABLE_GODOT_TYPES
									} else if (type == typeof(Godot.Variant) && csType.IsEnum) {
										// In this case we can actually convert the enum to an integer since Variants also store enums by integer.
										// In particular they discard type information.
										result = (Godot.Variant)udHandle->value;
										return storedType;
#endif
									}
									// Other types can't be supported here.
								}
							}
						} else if (tag == LuauTypeStorage.USERDATA_TAG_TYPE_WRAPPER) {
							UserdataHandle* udHandle = (UserdataHandle*)ToUserdata(index);
							UserdataType udType = udHandle->type;
							if (udType == UserdataType.GCHandle) {
								GCHandle gcHandle = GCHandle.FromIntPtr(udHandle->value);
								if (gcHandle.IsAllocated && gcHandle.Target is TypeWrapper referencedType) {
									if (type == typeof(object) || type == typeof(TypeWrapper)) {
										result = referencedType;
										return storedType;
									} else if (type == typeof(RuntimeTypeHandle)) {
										result = referencedType.CSharpType.TypeHandle;
										return storedType;
									} else if (type.IsAssignableTo(typeof(Type))) {
										result = referencedType.CSharpType;
										return storedType;
									}
								} else {
									Debugger.Break();
								}
							} else {
								Debugger.Break();
							}
						}
					}

				} else if (storedType == LuauType.LightUserdata) {
					if (type == typeof(StrongUserdataReference)) {
						result = new StrongUserdataReference(this, index);
						return storedType;
					}
				}
				if (type != typeof(object)) {
					foreach (MemberAccessMarshal marshal in MemberAccessMarshals) {
						if (marshal.TryCustomConvertLuauValue(this, index, out result)) {
							return storedType;
						}
					}
				}
				result = default;
				return null;
			}
		}

		/// <summary>
		/// Parses the objects from <paramref name="startIndex"/>, counting up, from the Luau stack and packs them into the provided <typeparamref name="TValueTuple"/>,
		/// a <see cref="ValueTuple"/>-related type of any size and layout. The number of indices read from the stack is determined by the total number of values stored in
		/// this struct. If the tuple is larger than the size of the stack, or a value cannot be parsed as the desired type, the affected values will be filled 
		/// with <see langword="default"/> unless <paramref name="requireTotalSuccess"/> is <see langword="true"/>.
		/// <para/>
		/// If possible, it is generally recommended to use <see cref="TryToManyObjectsArray"/>, as it will perform slightly better in certain cases, and is required
		/// for varargs.
		/// </summary>
		/// <typeparam name="TValueTuple"></typeparam>
		/// <param name="startIndex">The first stack index, inclusively, that will be read into the <paramref name="result"/>. Subsequent values are read upwards from here.</param>
		/// <param name="result">The resulting extracted value.</param>
		/// <param name="requireTotalSuccess">If <see langword="true"/>, all type conversions must be successful to return a successful result.</param>
		/// <param name="checkedArithmetic">If <see langword="true"/>, conversions to integer types are checked and will raise <see cref="OverflowException"/>.</param>
		public bool TryToManyObjectsTuple<TValueTuple>(int startIndex, out TValueTuple result, bool requireTotalSuccess = false, bool checkedArithmetic = true) {
			if (!ValueTupleAccessor.IsValueTupleType(typeof(TValueTuple))) {
				throw new ArgumentException("The provided type parameter must be a ValueTuple type.");
			}
			if (IsPseudoIndex(startIndex)) {
				throw new ArgumentException("The start index must be an absolute or relative stack index, and cannot be a pseudo-index or upvalue.", nameof(startIndex));
			}
			lock (_stateLock) {
				startIndex = AbsoluteIndex(startIndex);
				result = default!;

				Type[] desiredTypes = ValueTupleAccessor.GetValueTupleTypes(typeof(TValueTuple)).ToArray();
				int endIndex = startIndex + (desiredTypes.Length - 1);
				if (GetTop() < endIndex && requireTotalSuccess) return false;

				object?[] values = new object?[desiredTypes.Length];
				for (int typeIndex = 0; typeIndex < desiredTypes.Length; typeIndex++) {
					int stackIndex = typeIndex + startIndex;
					LuauType? readType = TryToObject(stackIndex, desiredTypes[typeIndex], out object? value, checkedArithmetic);
					if (readType == null && requireTotalSuccess) {
						result = default!;
						return false;
					}
					values[typeIndex] = value;
				}

				result = UnmanagedHacks.As<object, TValueTuple>(ValueTupleAccessor.MakeValueTuple(typeof(TValueTuple), values));
				return true;
			}
		}

		/// <summary>
		/// Starting from <paramref name="startIndex"/> on the stack, this will read each value going up towards the top of the stack
		/// and store it in the provided <paramref name="storage"/> array in order. If the <paramref name="storage"/> is <see langword="null"/>, 
		/// all values up to the top of the stack will be read and the array will be created based on that length. Otherwise, the length of the
		/// array determines the bounds of the object.
		/// </summary>
		/// <typeparam name="T"></typeparam>
		/// <param name="startIndex">The index of the first element to read on the Luau stack.</param>
		/// <param name="storage">A pre-sized array, to read a specified number of arguments, or <see langword="null"/> to read to the top of the Luau stack.</param>
		/// <param name="requireTotalSuccess">If <see langword="true"/>, all values must be convertible into <typeparamref name="T"/> (<c>nil</c> is considered valid and loads <see langword="default"/>).</param>
		/// <param name="checkedArithmetic">If <see langword="true"/>, conversions to integer types are checked and will raise <see cref="OverflowException"/>.</param>
		/// <param name="allowUnsafePartialCommit">If <see langword="true"/>, <paramref name="storage"/> is allowed to be partially instantiated and/or overwritten even if 
		/// failure occurs (by which the write will be incomplete). This will destroy the original state of the array, but introduces a performance gain when an existing 
		/// array is passed in. This makes no difference if <see langword="null"/> is passed in.</param>
		/// <returns></returns>
		public bool TryToManyObjectsArray<T>(int startIndex, ref T?[]? storage, bool requireTotalSuccess = false, bool checkedArithmetic = true, bool allowUnsafePartialCommit = false) {
			if (IsPseudoIndex(startIndex)) {
				throw new ArgumentException("The start index must be an absolute or relative stack index, and cannot be a pseudo-index or upvalue.", nameof(startIndex));
			}
			if (Unsafe.IsNullRef(in storage)) {
				throw new NullReferenceException("The storage array cannot be a null pointer.");
			}
			lock (_stateLock) {
				startIndex = AbsoluteIndex(startIndex);

				int top = GetTop();
				if (top - startIndex <= 0) {
					storage ??= [];
					return true;
				}

				int endIndexInclusive;
				T?[]? target = storage;
				if (target == null) {
					endIndexInclusive = top;
					target = new T[(endIndexInclusive - startIndex) + 1]; // Because the top is inclusive.
				} else {
					endIndexInclusive = startIndex + target.Length;
					if (endIndexInclusive > top) {
						if (requireTotalSuccess) return false;
						endIndexInclusive = top;
					}
					if (!allowUnsafePartialCommit) {
						// The array exists, but for safety we need to write to a temporary buffer.
						target = new T[target.Length];
					}
				}

				int writeHead = 0;
				for (int index = startIndex; index <= endIndexInclusive; index++) {
					LuauType? readType = TryToObject(index, out target[writeHead++], checkedArithmetic);
					if (readType == null && requireTotalSuccess) return false;
				}

				storage = target;
				return true;
			}
		}

		/// <summary>
		/// Starting from <paramref name="startIndex"/> on the stack, this will read each value going up towards the top of the stack
		/// and store it in the provided <paramref name="storage"/> array in order. If the <paramref name="storage"/> is <see langword="null"/>, 
		/// all values up to the top of the stack will be read and the array will be created based on that length. Otherwise, the length of the
		/// array determines the bounds of the object.
		/// </summary>
		/// <typeparam name="T"></typeparam>
		/// <param name="startIndex">The index of the first element to read on the Luau stack.</param>
		/// <param name="storage">A pre-sized array, to read a specified number of arguments, or <see langword="null"/> to read to the top of the Luau stack.</param>
		/// <param name="requireTotalSuccess">If <see langword="true"/>, all values must be convertible into <typeparamref name="T"/> (<c>nil</c> is considered valid and loads <see langword="default"/>).</param>
		/// <param name="checkedArithmetic">If <see langword="true"/>, conversions to integer types are checked and will raise <see cref="OverflowException"/>.</param>
		/// <returns></returns>
		public bool TryToManyObjectsArray<T>(int startIndex, ref ImmutableArray<T?> storage, bool requireTotalSuccess = false, bool checkedArithmetic = true) {
			if (IsPseudoIndex(startIndex)) {
				throw new ArgumentException("The start index must be an absolute or relative stack index, and cannot be a pseudo-index or upvalue.", nameof(startIndex));
			}
			if (Unsafe.IsNullRef(in storage)) {
				throw new NullReferenceException("The storage array cannot be a null pointer.");
			}
			lock (_stateLock) {
				startIndex = AbsoluteIndex(startIndex);

				int top = GetTop();
				if (top - startIndex <= 0) {
					if (storage.IsDefault) storage = [];
					return true;
				}

				int endIndexInclusive;
				T?[]? tempBuffer = storage.IsDefault ? null : storage.ToArray();
				if (tempBuffer == null) {
					endIndexInclusive = top;
					tempBuffer = new T[(endIndexInclusive - startIndex) + 1]; // Because the top is inclusive.
				} else {
					endIndexInclusive = startIndex + tempBuffer.Length;
					if (endIndexInclusive > top) {
						if (requireTotalSuccess) return false;
						endIndexInclusive = top;
					}
					tempBuffer = new T[tempBuffer.Length];
				}

				int writeHead = 0;
				for (int index = startIndex; index <= endIndexInclusive; index++) {
					LuauType? readType = TryToObject(index, out tempBuffer[writeHead++], checkedArithmetic);
					if (readType == null && requireTotalSuccess) return false;
				}

				storage = tempBuffer.ToImmutableArray();
				return true;
			}
		}

		/// <summary>
		/// Starting from <paramref name="startIndex"/> on the stack, this will read each value going up towards the top of the stack
		/// and store it in the provided <paramref name="storage"/> array in order, limited by the length of the array.
		/// </summary>
		/// <param name="startIndex">The index of the first element to read on the Luau stack.</param>
		/// <param name="storage">A pre-sized array, to read a specified number of arguments.</param>
		/// <param name="requireTotalSuccess">If <see langword="true"/>, all values must be convertible and present (<c>nil</c> is considered valid and loads <see langword="default"/>).</param>
		/// <param name="checkedArithmetic">If <see langword="true"/>, conversions to integer types are checked and will raise <see cref="OverflowException"/>.</param>
		/// <param name="allowUnsafePartialCommit">If <see langword="true"/>, <paramref name="storage"/> is allowed to be partially instantiated and/or overwritten even if 
		/// failure occurs (by which the write will be incomplete). This will destroy the original state of the array, but introduces a performance gain when an existing 
		/// array is passed in. This makes no difference if <see langword="null"/> is passed in.</param>
		/// <returns></returns>
		public bool TryToManyObjectsArray(int startIndex, ref Array storage, bool requireTotalSuccess = false, bool checkedArithmetic = true, bool allowUnsafePartialCommit = false) {
			ArgumentNullException.ThrowIfNull(storage);
			if (IsPseudoIndex(startIndex)) {
				throw new ArgumentException("The start index must be an absolute or relative stack index, and cannot be a pseudo-index or upvalue.", nameof(startIndex));
			}
			if (Unsafe.IsNullRef(in storage)) {
				throw new NullReferenceException("The storage array cannot be a null pointer.");
			}
			lock (_stateLock) {
				startIndex = AbsoluteIndex(startIndex);

				int top = GetTop();
				if (top - startIndex <= 0) {
					return true;
				}

				Array target = storage;
				Type elemType = target.GetType().GetElementType()!;
				int endIndexInclusive = startIndex + target.Length;
				if (endIndexInclusive > top) {
					if (requireTotalSuccess) return false;
					endIndexInclusive = top;
				}
				if (!allowUnsafePartialCommit) {
					// The array exists, but for safety we need to write to a temporary buffer.
					target = (Array)target.Clone();
				}

				int writeHead = 0;
				for (int index = startIndex; index <= endIndexInclusive; index++) {
					LuauType? readType = TryToObject(index, elemType, out object? result, checkedArithmetic);
					if (readType == null && requireTotalSuccess) return false;
					target.SetValue(result, writeHead++);
				}

				storage = target;
				return true;
			}
		}

		/// <summary>
		/// <strong>Intended for reading parameters, and thus has very specific behaviors.</strong>
		/// <para/>
		/// Starting from <paramref name="startIndex"/> on the stack, this will read each value going up towards the top of the stack
		/// and store it in the provided <paramref name="storage"/> array in order, limited by the length of the array.
		/// </summary>
		/// <param name="parameterName">The name of the varargs parameter.</param>
		/// <param name="startIndex">The index of the first element to read on the Luau stack.</param>
		/// <param name="storage">A pre-sized array, to read a specified number of arguments.</param>
		/// <param name="checkedArithmetic">If <see langword="true"/>, conversions to integer types are checked and will raise <see cref="OverflowException"/>.</param>
		/// <returns></returns>
		public void ToManyObjectsArrayOrError(string parameterName, int startIndex, Array storage, bool checkedArithmetic = true) {
			ArgumentNullException.ThrowIfNull(storage);
			if (IsPseudoIndex(startIndex)) {
				throw new ArgumentException("The start index must be an absolute or relative stack index, and cannot be a pseudo-index or upvalue.", nameof(startIndex));
			}
			if (Unsafe.IsNullRef(in storage)) {
				throw new NullReferenceException("The storage array cannot be a null pointer.");
			}
			lock (_stateLock) {
				startIndex = AbsoluteIndex(startIndex);

				int top = GetTop();
				if (top - startIndex <= 0) return;

				Array target = storage;
				Type elemType = target.GetType().GetElementType()!;
				int endIndexInclusive = startIndex + target.Length;
				if (endIndexInclusive > top) {
					endIndexInclusive = top;
				}

				int writeHead = 0;
				for (int index = startIndex; index <= endIndexInclusive; index++) {
					object? result;
					try {
						LuauType? type = TryToObject(index, elemType, out result, checkedArithmetic);
						if (type == null) {
							throw EError($"Invalid type for parameter '{parameterName}[{writeHead + 1}]' (expected {GetBestLuauTypeName(elemType)}, got {RichTypeNameOf(index)}).");
						}
					} catch (OverflowException) {
						throw EError($"Invalid value for parameter '{parameterName}[{writeHead + 1}]' ({ToNumberImplicit(index):R} exceeds the limits of type {elemType}).");
					}
					target.SetValue(result, writeHead++);
				}
			}
		}

		#endregion

		#region C# => Luau

		/// <summary>
		/// Push a C# object, boxed struct, or value to the stack. If the <paramref name="instance"/> is <see langword="null"/>, this is the same as
		/// <see cref="PushNil"/>. This has almost the same type support as <see cref="TryToObject"/>. It supports all primitive types, 
		/// (<see cref="bool"/>, <see cref="sbyte"/>, <see cref="byte"/>, <see cref="short"/>, <see cref="ushort"/>, <see cref="int"/>, <see cref="uint"/>,
		/// <see cref="long"/>, <see cref="ulong"/>, <see cref="ssize_t"/>, <see cref="size_t"/>, <see cref="char"/>, <see cref="float"/>, and <see cref="double"/>),
		/// <see cref="byte"/>[], <see cref="Type"/>, <see cref="RuntimeTypeHandle"/>, Vector types (<see cref="Vector2"/>, <see cref="Vector3"/>, <see cref="Vector4"/>, 
		/// <see cref="Vector128{T}"/> of <see cref="float"/>), <see cref="Quaternion"/>, <see cref="Plane"/>, <see cref="string"/>, <see cref="Godot.StringName"/>, 
		/// <see cref="Half"/>, <see cref="decimal"/>, the intermediary types provided by this library (<see cref="StrongFunctionReference"/>, 
		/// <see cref="StrongTableReference"/>, <see cref="StrongUserdataReference"/>, <see cref="LuauState"/>, <see cref="EventHandle"/>, and <see cref="EventConnection"/>). 
		/// This also supports boxing values, including into <see cref="ValueType"/> and <see cref="Enum"/>.
		/// <para/>
		/// <strong>Notice:</strong> Pushing managed objects <strong>always allocates a new <see cref="GCHandle"/> for that object.</strong> A new userdata is allocated
		/// every time. The exception to this is pushing <see cref="Type"/>, which pushes a light userdata instead (which is just a number).
		/// </summary>
		/// <param name="instance">The instance of an object to push.</param>
		/// <param name="checkedArithmetic">If true, certain casts will be checked. In particular this affects <see cref="ulong"/> and <see cref="nuint"/> which will raise <see cref="OverflowException"/> if greater than <see cref="long.MaxValue"/></param>
		/// <exception cref="OverflowException">If <paramref name="checkedArithmetic"/> is <see langword="true"/> and the input value is a <see cref="ulong"/> or <see cref="nuint"/> greater than <see cref="long.MaxValue"/>.</exception>
		public void Push<T>(T? instance, bool checkedArithmetic = false) {
			if (ValueTupleAccessor.IsValueTupleType(typeof(T))) throw new NotSupportedException($"ValueTuple types cannot be used in this method. Push each field manually in sequence.");
			if (IsNonBufferArray(typeof(T))) throw new NotSupportedException($"Array types cannot be used in this method, except for byte[] to store Buffers. Use PushArray instead.");

			lock (_stateLock) {
				if (instance is null) {
					PushNil();
					return;

				} else if (instance is string str) {
					PushString(str);
					return;
#if ENABLE_GODOT_TYPES
				} else if (instance is Godot.StringName strName) {
					PushString(strName);
					return;
#endif
				} else if (instance is sbyte s8) {
					PushInteger(s8);
					return;
				} else if (instance is byte u8) {
					PushInteger(u8);
					return;
				} else if (instance is short s16) {
					PushInteger(s16);
					return;
				} else if (instance is ushort u16) {
					PushInteger(u16);
					return;
				} else if (instance is int s32) {
					PushInteger(s32);
					return;
				} else if (instance is uint u32) {
					PushInteger(u32);
					return;
				} else if (instance is long s64) {
					PushInteger(s64);
					return;
				} else if (instance is ulong u64) {
					if (checkedArithmetic) {
						PushInteger(checked((long)u64));
					} else {
						PushInteger(unchecked((long)u64));
					}
					return;

				} else if (instance is ssize_t ssize) {
					PushInteger(ssize);
					return;

				} else if (instance is size_t size) {
					if (checkedArithmetic) {
						PushInteger(checked((long)size));
					} else {
						PushInteger(unchecked((long)size));
					}
					return;

				} else if (instance is Half f16) {
					PushNumber((double)f16);
					return;
				} else if (instance is float f32) {
					PushNumber(f32);
					return;
				} else if (instance is double f64) {
					PushNumber(f64);
					return;
				} else if (instance is decimal m) {
					if (decimal.IsInteger(m)) {
						if (m >= long.MinValue && m <= long.MaxValue) {
							PushInteger((long)m);
							return;
						}
					}
					PushNumber((double)m);
					return;
				} else if (instance is bool b) {
					PushBoolean(b);
					return;
				} else if (instance is Vector2 v2) {
					PushVector(v2);
					return;
				} else if (instance is Vector3 v3) {
					PushVector(v3);
					return;
				} else if (instance is Vector4 v4) {
					PushVector(v4);
					return;
				} else if (instance is Vector128<float> xmm) {
					PushVector(xmm);
					return;
				} else if (instance is Quaternion q) {
					PushVector(q.AsVector4());
					return;
				} else if (instance is Plane p) {
					PushVector(p.AsVector4());
					return;
				} else if (instance is StrongFunctionReference function) {
					function.PushToStack(this);
					return;
				} else if (instance is StrongTableReference table) {
					table.PushToStack(this);
					return;
				} else if (instance is StrongUserdataReference userdataHandle) {
					userdataHandle.PushToStack(this);
					return;
				} else if (instance is LuauState state) {
					PushThread(state);
					return;
				} else if (instance is byte[] buffer) {
					PushBuffer(buffer);
					return;
				} else if (instance is ImmutableArray<byte> bufferImmutable) {
					PushBuffer(bufferImmutable.AsSpan());
					return;
				} else if (instance is IEnumerable<byte> bufferEnumerable) {
					PushBuffer(bufferEnumerable.ToArray());
					return;
				} else if (instance is Delegate @delegate) {
					PushCSDelegate(@delegate);
					return;
				} else if (instance is ConstructorInfo ctor) {
					PushCSConstructor(ctor);
					return;
				} else if (instance is MethodInfo mtd) {
					PushCSMethod(mtd);
					return;
				} else if (instance is MethodBase mbase) {
					PushCSMethod(mbase);
					return;
				} else if (instance is Type type) {
					UserdataHandle* udHandle = NewUserdataTaggedWithMetatable<UserdataHandle>(LuauTypeStorage.USERDATA_TAG_TYPE_WRAPPER);
					*udHandle = UserdataHandle.Referencing(TypeWrapper.GetType(type));
					return;
				} else if (instance is RuntimeTypeHandle typeHandle) {
					Type resolvedType = Type.GetTypeFromHandle(typeHandle) ?? throw new ArgumentException("The provided type handle is not resolvable.");
					UserdataHandle* udHandle = NewUserdataTaggedWithMetatable<UserdataHandle>(LuauTypeStorage.USERDATA_TAG_TYPE_WRAPPER);
					*udHandle = UserdataHandle.Referencing(TypeWrapper.GetType(resolvedType));
					return;
				} else if (instance is TypeWrapper typeWrapper) {
					UserdataHandle* udHandle = NewUserdataTaggedWithMetatable<UserdataHandle>(LuauTypeStorage.USERDATA_TAG_TYPE_WRAPPER);
					*udHandle = UserdataHandle.Referencing(typeWrapper);
					return;

				} else {
					// n.b. IT IS INTENTIONAL THAT EXTENSIONTYPEDECLARATION FALLS HERE.
					UserdataHandle* udHandle = NewUserdataTaggedWithMetatable<UserdataHandle>(LuauTypeStorage.USERDATA_TAG_CSHARP_INSTANCE);
					if (RuntimeHelpers.IsReferenceOrContainsReferences<T>()) {
						*udHandle = UserdataHandle.Referencing(instance);
					} else {
						*udHandle = UserdataHandle.Storing(in instance);
					}
					return;
				}
			}
		}

		/// <inheritdoc cref="Push{T}"/>
		/// <param name="instance">The instance of an object to push.</param>
		/// <param name="checkedArithmetic">If true, certain casts will be checked. In particular this affects <see cref="ulong"/> and <see cref="nuint"/> which will raise <see cref="OverflowException"/> if greater than <see cref="long.MaxValue"/></param>
		public void Push(object? instance, bool checkedArithmetic = false) {
			if (instance is not null) {
				Type instanceType = instance.GetType();
				if (ValueTupleAccessor.IsValueTupleType(instanceType)) throw new NotSupportedException($"ValueTuple types cannot be used in this method. Push each field manually in sequence.");
				if (IsNonBufferArray(instanceType)) throw new NotSupportedException($"Array types cannot be used in this method, except for byte[] to store Buffers. Use PushArray instead.");
			}

			lock (_stateLock) {
				if (instance is null) {
					PushNil();
					return;

				} else if (instance is string str) {
					PushString(str);
					return;
#if ENABLE_GODOT_TYPES
				} else if (instance is Godot.StringName strName) {
					PushString(strName);
					return;
#endif
				} else if (instance is sbyte s8) {
					PushInteger(s8);
					return;
				} else if (instance is byte u8) {
					PushInteger(u8);
					return;
				} else if (instance is short s16) {
					PushInteger(s16);
					return;
				} else if (instance is ushort u16) {
					PushInteger(u16);
					return;
				} else if (instance is int s32) {
					PushInteger(s32);
					return;
				} else if (instance is uint u32) {
					PushInteger(u32);
					return;
				} else if (instance is long s64) {
					PushInteger(s64);
					return;
				} else if (instance is ulong u64) {
					if (checkedArithmetic) {
						PushInteger(checked((long)u64));
					} else {
						PushInteger(unchecked((long)u64));
					}
					return;

				} else if (instance is ssize_t ssize) {
					PushInteger(ssize);
					return;

				} else if (instance is size_t size) {
					if (checkedArithmetic) {
						PushInteger(checked((long)size));
					} else {
						PushInteger(unchecked((long)size));
					}
					return;

				} else if (instance is Half f16) {
					PushNumber((double)f16);
					return;
				} else if (instance is float f32) {
					PushNumber(f32);
					return;
				} else if (instance is double f64) {
					PushNumber(f64);
					return;
				} else if (instance is decimal m) {
					if (decimal.IsInteger(m)) {
						if (m >= long.MinValue && m <= long.MaxValue) {
							PushInteger((long)m);
							return;
						}
					}
					PushNumber((double)m);
					return;
				} else if (instance is bool b) {
					PushBoolean(b);
					return;
				} else if (instance is Vector2 v2) {
					PushVector(v2);
					return;
				} else if (instance is Vector3 v3) {
					PushVector(v3);
					return;
				} else if (instance is Vector4 v4) {
					PushVector(v4);
					return;
				} else if (instance is Vector128<float> xmm) {
					PushVector(xmm);
					return;
				} else if (instance is Quaternion q) {
					PushVector(q.AsVector4());
					return;
				} else if (instance is Plane p) {
					PushVector(p.AsVector4());
					return;
				} else if (instance is StrongFunctionReference function) {
					function.PushToStack(this);
					return;
				} else if (instance is StrongTableReference table) {
					table.PushToStack(this);
					return;
				} else if (instance is StrongUserdataReference userdataHandle) {
					userdataHandle.PushToStack(this);
					return;
				} else if (instance is LuauState state) {
					PushThread(state);
					return;
				} else if (instance is byte[] buffer) {
					PushBuffer(buffer);
					return;
				} else if (instance is ImmutableArray<byte> bufferImmutable) {
					PushBuffer(bufferImmutable.AsSpan());
					return;
				} else if (instance is IEnumerable<byte> bufferEnumerable) {
					PushBuffer(bufferEnumerable.ToArray());
					return;
				} else if (instance is Delegate @delegate) {
					PushCSDelegate(@delegate);
					return;
				} else if (instance is ConstructorInfo ctor) {
					PushCSConstructor(ctor);
					return;
				} else if (instance is MethodInfo mtd) {
					PushCSMethod(mtd);
					return;
				} else if (instance is MethodBase mbase) {
					PushCSMethod(mbase);
					return;
				} else if (instance is Type type) {
					UserdataHandle* udHandle = NewUserdataTaggedWithMetatable<UserdataHandle>(LuauTypeStorage.USERDATA_TAG_TYPE_WRAPPER);
					*udHandle = UserdataHandle.Referencing(TypeWrapper.GetType(type));
					return;
				} else if (instance is RuntimeTypeHandle typeHandle) {
					Type resolvedType = Type.GetTypeFromHandle(typeHandle) ?? throw new ArgumentException("The provided type handle is not resolvable.");
					UserdataHandle* udHandle = NewUserdataTaggedWithMetatable<UserdataHandle>(LuauTypeStorage.USERDATA_TAG_TYPE_WRAPPER);
					*udHandle = UserdataHandle.Referencing(TypeWrapper.GetType(resolvedType));
					return;
				} else if (instance is TypeWrapper typeWrapper) {
					UserdataHandle* udHandle = NewUserdataTaggedWithMetatable<UserdataHandle>(LuauTypeStorage.USERDATA_TAG_TYPE_WRAPPER);
					*udHandle = UserdataHandle.Referencing(typeWrapper);
					return;

				} else {
					// n.b. IT IS INTENTIONAL THAT EXTENSIONTYPEDECLARATION FALLS HERE.
					UserdataHandle* udHandle = NewUserdataTaggedWithMetatable<UserdataHandle>(LuauTypeStorage.USERDATA_TAG_CSHARP_INSTANCE);
					*udHandle = UserdataHandle.Referencing(instance);
					return;
				}
			}
		}

		/// <summary>
		/// Pushes an array to this state. This can push the array as a new <c>table</c>, or it can push each value individually in 
		/// sequence, depending on the value of <paramref name="asTable"/>.
		/// <para/>
		/// When pushing as a table, recursive references are supported, however when flattening (pushing each value in sequence), it is not
		/// as this would result in an infinite length sequence.
		/// </summary>
		/// <param name="array">The array to push to the stack.</param>
		/// <param name="asTable">If <see langword="true"/>, the value is pushed as a table. Note that this does support nested and recursive arrays.</param>
		/// <param name="checkedArithmetic">If true, certain casts will be checked. In particular this affects <see cref="ulong"/> and <see cref="nuint"/> which will raise <see cref="OverflowException"/> if greater than <see cref="long.MaxValue"/></param>
		public void PushArray(Array array, bool asTable, bool checkedArithmetic = false) {
			lock (_stateLock) {
				int top = GetTop();
				try {
					PushArrayInternal(array, asTable, checkedArithmetic, []);
				} catch {
					// Revert the stack if it breaks. Also clean up the stack since we may have allocated a lot.
					SetTop(top);
					IssueGCCommand(LuauGCCommand.Collect);
				}
			}
		}

		private void PushArrayInternal(Array array, bool asTable, bool checkedArithmetic, Dictionary<object, int> cyclicReferences) {
			if (cyclicReferences.TryGetValue(array, out int oldStackIndex)) {
				if (!asTable) throw new NotSupportedException($"Cyclic arrays cannot be pushed to the stack in sequence. Consider setting {nameof(asTable)}=true.");
				PushValue(oldStackIndex);
				return;
			}

			if (asTable) {
				NewArray(array.Length);
				int table = GetTop();
				cyclicReferences.Add(array, table);
				for (int i = 0; i < array.Length; i++) {
					object? value = array.GetValue(i);
					if (value is Array subArray) {
						PushArrayInternal(subArray, asTable, checkedArithmetic, cyclicReferences);
						RawSetI(table, i + 1);
					} else {
						Push(value, checkedArithmetic);
						RawSetI(table, i + 1);
					}
				}
			} else {
				cyclicReferences.Add(array, int.MaxValue);
				for (int i = 0; i < array.Length; i++) {
					object? value = array.GetValue(i);
					if (value is Array subArray) {
						PushArrayInternal(subArray, asTable, checkedArithmetic, cyclicReferences);
					} else if (value is IEnumerable subEnumerable) {
						PushArrayInternal(subEnumerable, asTable, checkedArithmetic, cyclicReferences);
					} else {
						Push(value, checkedArithmetic);
					}
				}
			}
		}

		/// <inheritdoc cref="PushArray(Array, bool, bool)"/>
		public void PushArray(IEnumerable array, bool asTable, bool checkedArithmetic = false) {
			lock (_stateLock) {
				int top = GetTop();
				try {
					PushArrayInternal(array, asTable, checkedArithmetic, []);
				} catch {
					// Revert the stack if it breaks. Also clean up the stack since we may have allocated a lot.
					SetTop(top);
					IssueGCCommand(LuauGCCommand.Collect);
				}
			}
		}

		private void PushArrayInternal(IEnumerable array, bool asTable, bool checkedArithmetic, Dictionary<object, int> cyclicReferences) {
			if (cyclicReferences.TryGetValue(array, out int oldStackIndex)) {
				if (!asTable) throw new NotSupportedException($"Cyclic arrays cannot be pushed to the stack in sequence. Consider setting {nameof(asTable)}=true.");
				PushValue(oldStackIndex);
				return;
			}

			if (asTable) {
				NewTable();
				int table = GetTop();
				cyclicReferences.Add(array, table);
				int i = 0;
				foreach (object? value in array) {
					i++; // Do this first because Lua is 1-indexed.
					if (value is Array subArray) {
						PushArrayInternal(subArray, asTable, checkedArithmetic, cyclicReferences);
						RawSetI(table, i);
					} else {
						Push(value, checkedArithmetic);
						RawSetI(table, i);
					}
				}
			} else {
				cyclicReferences.Add(array, int.MaxValue);
				foreach (object? value in array) {
					if (value is Array subArray) {
						PushArrayInternal(subArray, asTable, checkedArithmetic, cyclicReferences);
					} else if (value is IEnumerable subEnumerable) {
						PushArrayInternal(subEnumerable, asTable, checkedArithmetic, cyclicReferences);
					} else {
						Push(value, checkedArithmetic);
					}
				}
			}
		}


		/// <summary>
		/// A variant of <see cref="PushCFunction(LuauCFunction, string, int)"/> which automatically processes and wraps
		/// an entire C# Delegate. This supports both static delegates and closures, and also supports <see cref="MulticastDelegate"/>.
		/// <para/>
		/// The pushed function inherits the environment of the executing function <strong><em>at the time this method is called.</em></strong>
		/// It can be overridden using <see cref="SetFunctionEnvironment(int)"/>. If this is a top level function (i.e. the executing code is the
		/// actual code loaded into the state itself, top level code) then it will fall back to <see cref="LUA_GLOBALSINDEX"/> instead. As a note,
		/// an inherited table is a stored reference. This means that if the globals table is replaced via <see cref="Replace"/>, any function
		/// which inherited the global table will still have a reference to the old global table. Only top level functions actively reference
		/// the current globals table each time the environment is queried.
		/// </summary>
		/// <param name="delegate">The delegate to push to the stack.</param>
		public void PushCSDelegate(Delegate @delegate) {
			LuauCFunction cfunc = MethodAdapter.MakeAdapter(@delegate);

			lock (_stateLock) {
				bool isStatic = @delegate.Method.IsStatic;
				bool hasSingleTarget = @delegate.HasSingleTarget;
				if (isStatic && hasSingleTarget) {
					// For a static, single-target delegate, the method reference is exact. Simple code.
					PushCFunction(cfunc, cfunc.Method.Name, 0);

				} else {
					// But otherwise, we need to push as a closure.
					// From MSDN: "Each delegate in the array represents exactly one method."
					// ^ https://learn.microsoft.com/en-us/dotnet/api/system.delegate.getinvocationlist?view=net-10.0
					if (!CheckStack(4)) Error("Stack overflow! Unable to allocate the stack space to push upvalues for a C# delegate.");

					// We need to push each method in the invocation list as well as its targets.
					Delegate[] invocationList = @delegate.GetInvocationList();
					NewArray(invocationList.Length); // { function, target, function, target, ... }
					for (int i = 0; i < invocationList.Length; i++) {
						Delegate invocation = invocationList[i];
						LuauCFunction luauFunction = MethodAdapter.MakeAdapter(invocation);
						object? target = invocation.Target;

						PushCFunction(luauFunction, luauFunction.Method.Name, 0);
						RawSetI(-2, (i << 1) + 1);
						Push(target);
						RawSetI(-2, (i << 1) + 2);
					}

					PushInteger(invocationList.Length);
					string name;
					if (hasSingleTarget) {
						name = $"{cfunc.Method.Name} (Closure)";
					} else {
						name = $"<C# MulticastDelegate Wrapper>";
					}
					PushCFunctionPtr(&CSClosureInvocationHelper, name, 2);
				}

			}
		}

		[UnmanagedCallersOnly]
		private static int CSClosureInvocationHelper(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				int amount = (int)state.ToIntegerExplicit(UpvalueIndex(2));
				if (amount > 1) {
					int argN = state.GetTop();
					if (!state.CheckStack(4 + argN)) return state.Error("Stack overflow! Unable to push closure variables.");
					// In this case, we have to push every argument every time.
					for (int i = 0; i < amount; i++) {
						// Function:
						state.RawGetI(UpvalueIndex(1), (i << 1) + 1);
						// Target:
						LuauType type = state.RawGetI(UpvalueIndex(1), (i << 1) + 2);
						if (type == LuauType.Nil) state.Pop();

						// ... Then re-push every argument:
						for (int j = 1; j <= argN; j++) {
							state.PushValue(j);
						}

						// Call function, no return value no matter what.
						// If it errors, let the error propagate.
						state.Call(argN + (type != LuauType.Nil ? 1 : 0), 0);
					}
					return 0;

				} else if (amount == 1) {
					// Slight optimization in that there is no need to push every argument again.
					// This one also might return a value. Multicast cannot do that (except for task).
					if (!state.CheckStack(4)) return state.Error("Stack overflow! Unable to push closure variables.");
					state.RawGetI(UpvalueIndex(1), 1);
					state.Insert(1);

					LuauType type = state.RawGetI(UpvalueIndex(1), 2);
					if (type == LuauType.Nil) {
						state.Pop();
					} else {
						state.Insert(2);
					}

					// Call with everything on the stack, subtract 1 since the function itself is on the stack too.
					state.Call(state.GetTop() - 1, LUA_MULTRET);
					return state.GetTop();
				}

				return 0;
			} finally {
				state.ExitLock();
			}
		}

		/// <summary>
		/// A variant of <see cref="PushCFunction(LuauCFunction, string, int)"/> which automatically processes and wraps
		/// an entire C# method statically. If the method is an instance method, this generates a "pseudo-static" method (a static method
		/// with an identical signature, except the "this" parameter is a literal parameter and takes the first position). This means the
		/// method expects its first parameter to be an instance of the type to invoke on. This is useful for the generated code as the calling
		/// scheme is exactly the same in the underlying machine code.
		/// <para/>
		/// The pushed function inherits the environment of the executing function <strong><em>at the time this method is called.</em></strong>
		/// It can be overridden using <see cref="SetFunctionEnvironment(int)"/>. If this is a top level function (i.e. the executing code is the
		/// actual code loaded into the state itself, top level code) then it will fall back to <see cref="LUA_GLOBALSINDEX"/> instead. As a note,
		/// an inherited table is a stored reference. This means that if the globals table is replaced via <see cref="Replace"/>, any function
		/// which inherited the global table will still have a reference to the old global table. Only top level functions actively reference
		/// the current globals table each time the environment is queried.
		/// <para/>
		/// See also: <see cref="PushCSDelegate(Delegate)"/>
		/// </summary>
		/// <param name="method"></param>
		public void PushCSMethod(MethodInfo method) {
			LuauCFunction cfunc = MethodAdapter.MakeAdapter(method);
			PushCFunction(cfunc, cfunc.Method.Name, 0);
		}

		/// <inheritdoc cref="PushCSMethod(MethodInfo)"/>
		public void PushCSConstructor(ConstructorInfo method) {
			LuauCFunction cfunc = MethodAdapter.MakeAdapter(method);
			PushCFunction(cfunc, cfunc.Method.Name, 0);
		}

		/// <inheritdoc cref="PushCSMethod(MethodInfo)"/>
		public void PushCSMethod(MethodBase method) {
			if (method is ConstructorInfo ctor) {
				PushCSConstructor(ctor);
			} else if (method is MethodInfo mtd) {
				PushCSMethod(mtd);
			}
			throw new ArgumentException("The method must be either a ConstructorInfo or MethodInfo");
		}


		#endregion

		#region Metadata

		private string GetBestLuauTypeName(Type csType) {
			if (csType.IsPrimitive) {
				// C#: The primitive types are Boolean, Byte, SByte, Int16, UInt16, Int32, UInt32, Int64, UInt64, IntPtr, UIntPtr, Char, Double, and Single.
				if (csType == typeof(bool)) {
					return TypeNameOf(LuauType.Boolean);
				} else if (csType == typeof(float) || csType == typeof(double)) {
					return TypeNameOf(LuauType.Number);
				} else {
					return TypeNameOf(LuauType.Integer);
				}
			} else if (csType == typeof(Vector2) || csType == typeof(Vector3) || csType == typeof(Vector4) || csType == typeof(Vector128<float>)) {
				return TypeNameOf(LuauType.Vector);
			} else if (csType == typeof(string)) {
				return TypeNameOf(LuauType.String);
			} else if (csType == typeof(byte[])) {
				return TypeNameOf(LuauType.Buffer);
			}
			return csType.Name;
		}

		/// <summary>
		/// A custom version of <see cref="ToStringImplicit(int)"/> that has unique behavior for non-string types,
		/// like functions and C# type references.
		/// </summary>
		/// <param name="index">The index of the value on the stack to print.</param>
		/// <param name="useMetamethod">If true, the <c>__tostring</c> metamethod is used on tables and userdatas, when available.</param>
		/// <returns></returns>
		public string ToStringRich(int index, bool useMetamethod) {
			lock (_stateLock) {
				LuauType type = TypeOf(index);
				if (type == LuauType.Nil) {
					return "nil";
				} else if (type == LuauType.None) {
					return "no value";
				} else if (type == LuauType.Boolean) {
					return ToBooleanExplicit(index) ? "true" : "false";
				} else if (type == LuauType.Number) {
					return ToNumberExplicit(index).ToString("R");
				} else if (type == LuauType.Integer) {
					return ToIntegerExplicit(index).ToString();
				} else if (type == LuauType.Vector) {
					return ToVector(index).ToString();
				} else if (type == LuauType.Thread) {
					LuauState thread = ToThread(index)!;
					if (thread == GlobalStatePrivate) {
						return "LuauState :: CORE STATE";
					} else {
						LuauCustomThreadData? threadData = thread.GetThreadData();
						if (threadData != null) {
							return $"LuauState :: {threadData.Name}";
						} else {
							return $"coroutine @ 0x{((size_t)ToPointer(index)):X16}";
						}
					}
				} else if (type == LuauType.Buffer) {
					int length = ObjLen(index);
					return $"byte[{length}] @ 0x{((size_t)ToPointer(index)):X16}";
				} else if (type == LuauType.Table) {
					if (useMetamethod && GetMetatableField(index, "__tostring") && IsFunction(-1)) {
						// n.b. Future Xan: GetMetatableField does not edit the stack when unsuccessful.
						PushValue(index);
						Call(1, 1);
						string? result = ToStringExplicit(-1, false); // Yes, explicit
						Pop();
						if (result != null) {
							return result;
						}
					}
					return $"table @ 0x{((size_t)ToPointer(index)):X16}";
				} else if (type == LuauType.Function) {
					void* ptr = ToPointer(index);
					string? functionName = GetFunctionName(index);
					if (IsCFunction(index)) {
						return $"C# Method :: {functionName} @ 0x{(size_t)ptr:X16}";
					} else {
						if (ptr == null) {
							return $"Lua Function :: {functionName ?? "<nil, somehow?>"} @  <? ERROR NO ADDRESS ?>";
						} else {
							if (string.IsNullOrWhiteSpace(functionName)) {
								functionName = "<anonymous function>";
							}
							return $"Lua Function :: {functionName} @ 0x{(size_t)ptr:X16}";
						}
					}

				} else if (type == LuauType.Userdata) {
					void* ptr = ToPointer(index);
					string? asString = null;
					if (useMetamethod) {
						asString = ToStringExplicit(index, true);
					}
					return asString ?? $"userdata @ 0x{(size_t)ptr:X16}";

				} else if (type == LuauType.LightUserdata) {
					void* ptr = ToPointer(index);
					string? asString = null;
					if (useMetamethod) {
						asString = ToStringExplicit(index, true);
					}
					return asString ?? $"0x{(size_t)ptr:X16}"; // Just the address alone, since that's what light userdata is.

				} else {
					string? asString = useMetamethod ? ToStringImplicit(index, true) : null;
					return asString ?? $"<unhandled type {type}>";

				}
			}
		}

		/// <summary>
		/// A more advanced version of <see cref="TypeNameOf"/> that will extract the specific class of
		/// (light)userdatas.
		/// </summary>
		/// <param name="index">The index on the stack to get the type name from.</param>
		/// <returns></returns>
		public string RichTypeNameOf(int index) {
			lock (_stateLock) {
				LuauType type = TypeOf(index);
				switch (type) {
					case LuauType.None:
						return "no value";
					case LuauType.Nil:
						return "nil";
						/*
						case LuauType.Boolean:
							return "boolean";
						case LuauType.Number:
							return "number";
						case LuauType.Integer:
							return "integer";
						case LuauType.Vector:
							return "vector";
						case LuauType.String:
							return "string";
						case LuauType.Table:
							return "table";
						case LuauType.Function:
							return "function";
						case LuauType.Thread:
							return "thread";
						case LuauType.Buffer:
							return "buffer";
						case LuauType.Class:
							return "class";
						case LuauType.Object:
							return "object";

						case LuauType.DeadKey:
							return "dead key";
						case LuauType.Proto:
							return "closure prototype";
						case LuauType.UpVal:
							return "upvalue";
						*/
				}

				if (type == LuauType.Userdata) {
					int tag = GetUserdataTag(index);
					if (tag is LuauTypeStorage.USERDATA_TAG_CSHARP_INSTANCE or LuauTypeStorage.USERDATA_TAG_TYPE_WRAPPER) {
						UserdataHandle* udHandle = (UserdataHandle*)ToUserdata(index);
						if (tag == LuauTypeStorage.USERDATA_TAG_TYPE_WRAPPER) {
							GCHandle gcHandle = GCHandle.FromIntPtr(udHandle->value);
							if (!gcHandle.IsAllocated) throw new InvalidOperationException("Corrupted userdata; GCHandle was not allocated.");
							return ((TypeWrapper)gcHandle.Target!).FullName;
						} else {
							TypeWrapper? wrapper = udHandle->StoredType;
							if (wrapper != null) return wrapper.Name;
						}
						return "void (invalid userdata)";
					}
				}

				return TypeNameOf(type);
			}
		}

		/// <summary>
		/// Returns the <see cref="Type"/> associated with the userdata on the stack at the provided <paramref name="index"/>.
		/// Returns <see langword="null"/> if value is not tagged userdata (which includes nil/no value).
		/// <para/>
		/// If this userdata is a type declaration, this returns the declared type.
		/// </summary>
		/// <param name="index">The index on the stack to get the type from.</param>
		/// <returns></returns>
		public TypeWrapper? TypeOfUserdata(int index) {
			lock (_stateLock) {
				LuauType valueType = TypeOf(index);
				if (valueType == LuauType.Userdata) {
					int tag = GetUserdataTag(index);
					if (ObjLen(index) == sizeof(UserdataHandle)) {
						if (tag == LuauTypeStorage.USERDATA_TAG_CSHARP_INSTANCE) {
							// Read from the typeHandle
							UserdataHandle* udHandle = (UserdataHandle*)ToUserdata(index);
							return udHandle->StoredType;

						} else if (tag is LuauTypeStorage.USERDATA_TAG_TYPE_WRAPPER) {
							// If it's an explicit type storage declaration though, read the literal value
							UserdataHandle* udHandle = (UserdataHandle*)ToUserdata(index);
							if (udHandle->type != UserdataType.GCHandle) throw new InvalidOperationException("Corrupted userdata; tag expected type storage, but userdata was not wrapping a GCHandle to a type!");

							GCHandle gcHandle = GCHandle.FromIntPtr(udHandle->value);
							if (!gcHandle.IsAllocated) throw new InvalidOperationException("Corrupted userdata; GCHandle was not allocated.");

							// Let the cast exception through.
							return (TypeWrapper)gcHandle.Target!;
						}
					}
				}
				return null;
			}
		}

		/// <summary>
		/// An extension of <see cref="TypeOfUserdata(int)"/> that works on every Luau type.
		/// <para/>
		/// This returns <see langword="null"/> if the index is out of range of the Luau stack, or if the value is
		/// <see cref="LuauType.Nil"/>.
		/// <para/>
		/// Tables and Functions return <see cref="StrongTableReference"/> and <see cref="StrongFunctionReference"/>.
		/// Threads return <see cref="LuauState"/>. Vectors return <see cref="Vector4"/>.
		/// (Light) Userdatas will try to use <see cref="TypeOfUserdata(int)"/>, but if that fails, it will fall back
		/// to returning <see cref="StrongUserdataReference"/>. Buffers return <see cref="byte"/>[].
		/// </summary>
		/// <param name="index"></param>
		/// <returns></returns>
		public TypeWrapper? TypeOfAny(int index) {
			lock (_stateLock) {
				LuauType type = TypeOf(index);
				if (type == LuauType.Userdata) {
					return TypeOfUserdata(index);
				} else {
					Type? realType = type switch {
						LuauType.Nil or LuauType.None => null,
						LuauType.Boolean => typeof(bool),
						LuauType.Number => typeof(double),
						LuauType.Integer => typeof(long),
						LuauType.Vector => typeof(Vector4),
						LuauType.String => typeof(string),
						LuauType.Table => typeof(StrongTableReference),
						LuauType.Function => typeof(StrongFunctionReference),
						LuauType.Thread => typeof(LuauState),
						LuauType.Buffer => typeof(byte[]),
						LuauType.LightUserdata => typeof(StrongUserdataReference),
						_ => null
					};
					if (realType == null) return null;
					return new TypeWrapper(realType);
				}
			}
		}

		/// <summary>
		/// A helper method which converts an enum value into a string by analyzing its values. This assembles it in the form of
		/// <c>TypeName[Flag1 | Flag2 | Flag3 | ... | 0xABCD]</c> where all named flags are first, and then any numeric value that
		/// is not covered by any flags is added as a hex value.
		/// <para/>
		/// If the enum is not a flag-type enum, it will try to get the named constant. If none exists, the numeric value is displayed
		/// as hex. If the value is zero and is not named, it is displayed as "&lt;none&gt;".
		/// </summary>
		/// <param name="value"></param>
		/// <returns></returns>
		public static string EnumToStringShared(Enum value) {
			Type type = value.GetType();
			bool isFlags = type.GetCustomAttribute<FlagsAttribute>() != null;
			if (isFlags) {
				Array values = Enum.GetValues(type);
				List<string> namedFlags = [];
				ulong value64 = EnumIntConverter.EnumAsUInt64(value);
				foreach (Enum defined in values) {
					ulong defined64 = EnumIntConverter.EnumAsUInt64(defined);
					if ((value64 & defined64) != 0) {
						bool isPO2 = defined64 != 0 && (defined64 & (defined64 - 1)) == 0;
						if (isPO2) {
							namedFlags.Add(Enum.GetName(type, defined)!);
							value64 &= ~defined64;
						}
					}
				}
				if (value64 != 0) {
					namedFlags.Add(value.GetTypeCode() switch {
						TypeCode.Byte or TypeCode.SByte => $"0x{value64:X2}",
						TypeCode.UInt16 or TypeCode.Int16 => $"0x{value64:X4}",
						TypeCode.UInt32 or TypeCode.Int32 => $"0x{value64:X8}",
						TypeCode.UInt64 or TypeCode.Int64 => $"0x{value64:X16}",
						_ => throw new NotSupportedException($"Size of enum backing type is not supported (expected 1, 2, 4, or 8. Are you in the future?)"),
					});
				}
				if (namedFlags.Count == 0) {
					return $"{type.Name}[{Enum.GetName(type, 0) ?? "<none>"}]";
				} else {
					return $"{type.Name}[{string.Join(" | ", namedFlags)}]";
				}
			} else {
				string? name = Enum.GetName(type, value);
				if (name == null) {
					ulong value64 = EnumIntConverter.EnumAsUInt64(value);
					if (value64 == 0) {
						return $"{type.Name}[<none>]";
					} else {
						return value.GetTypeCode() switch {
							TypeCode.Byte or TypeCode.SByte => $"{type.Name}[0x{value64:X2}]",
							TypeCode.UInt16 or TypeCode.Int16 => $"{type.Name}[0x{value64:X4}]",
							TypeCode.UInt32 or TypeCode.Int32 => $"{type.Name}[0x{value64:X8}]",
							TypeCode.UInt64 or TypeCode.Int64 => $"{type.Name}[0x{value64:X16}]",
							_ => throw new NotSupportedException($"Size of enum backing type is not supported (expected 1, 2, 4, or 8. Are you in the future?)"),
						};
					}
				} else {
					return $"{type.Name}[{name}]";
				}
			}
		}

		#endregion

		private static void FirstChanceExceptionHandler(object? sender, FirstChanceExceptionEventArgs e) {
			if (Current != null) {
				Exception exc = e.Exception;
				if (exc is SEHException) return; // Prevent recursion
				string message = exc.Message;
				try {
					LuauDebugInfo debugInfo = new LuauDebugInfo();
					Current.GetDebugInfoForLog(1, debugInfo);
					if (exc is LuauStatusException lse) {
						//message += "\n" + exc.StackTrace;
						InvokeLog(Current, LogKind.Error, message, debugInfo);
					} else {
						StackTrace st = new StackTrace(exc, true);
						StackFrame[] frames = st.GetFrames();
						string? trace = Current.DebugTrace();

						// This disgusting hack attempts to replace Luau's error lines.
						// with the actual line from the stack trace made by C#, so we get file and line information.

						// It's expensive and it's shitty, but I'm not *as* concerned with error path performance.
						// The procedure looks for lines matching: [C] function asdfg MD[0x01234567]
						// Then it finds that MD on the end, which is the metadata token in hex, attempts to parse as int,
						// uses that to match a method in the StackFrames, and if found, makes a string which uses C# debug info.

						StringBuilder newTrace = new StringBuilder();
						Regex functionLineRegex = CFunctionLineRegex();
						if (!string.IsNullOrWhiteSpace(trace)) {
							Span<Range> ranges = stackalloc Range[256];
							int count = trace.Split(ranges, '\n');
							for (int i = 0; i < count; i++) {
								(int start, int length) = ranges[i].GetOffsetAndLength(trace.Length);
								Match match = functionLineRegex.Match(trace, start, length);
								if (match.Success && int.TryParse(match.Groups[1].ValueSpan, NumberStyles.HexNumber, null, out int md)) {
									StackFrame? frame = frames.FirstOrDefault(frame => frame.GetMethod()?.MetadataToken == md);
									if (frame != null) {
										string? file = frame.GetFileName();
										int lineNumber = frame.GetFileLineNumber();
										MethodBase method = frame.GetMethod()!;
										int il = frame.GetILOffset();
										newTrace.Append($"[C#] method {method.DeclaringType?.FullName}::{method.Name}:{lineNumber} [IL+0x{il:X4}]{(file != null ? $" in {file}" : string.Empty)}");
										newTrace.AppendLine();
										continue;
									}
								}
								newTrace.Append(trace[ranges[i]]);
								newTrace.AppendLine();
							}
							message += "\n" + newTrace.ToString();
						}

						InvokeLog(Current, LogKind.Error, message, debugInfo);
					}
				} catch { }

				// And perhaps the most vital thing here:
				// Raise an error in the current state! This will allow C# exceptions to terminate it.
				NativeBindings.luaL_errorL(Current._state, message);
			}
		}

		/// <summary>
		/// The destructor for userdatas which are represented by <see cref="UserdataHandle"/>
		/// </summary>
		/// <param name="L">The luau state</param>
		/// <param name="userdataMemoryBlock">The pointer to userdata.</param>
		[UnmanagedCallersOnly]
		private static void SharedUserdataDestructor(lua_State* L, void* userdataMemoryBlock) {
			UserdataHandle* handle = (UserdataHandle*)userdataMemoryBlock;
			if (handle->type == UserdataType.UnmanagedMemory) {
				// Free the unmanaged memory block.
				NativeMemory.AlignedFree((void*)handle->value);

			} else if (handle->type is UserdataType.TinyUnmanagedMemory or UserdataType.Enum) {
				// Nothing here. The userdata itself *is* the value.

			} else if (handle->type == UserdataType.GCHandle) {
				// Free the GCHandle
				GCHandle gcHandle = GCHandle.FromIntPtr(handle->value);
				if (gcHandle.IsAllocated) {
					gcHandle.Free();
				} else {
					throw new InvalidOperationException("Unexpected scenario where GCHandle was not allocated.");
				}

			} else if (handle->type == UserdataType.None) {
				throw new InvalidOperationException($"This {nameof(UserdataHandle)} has already been freed, or was uninitialized!");

			} else {
				throw new NotSupportedException($"Unknown {nameof(UserdataHandle)} type!");
			}

			handle->type = UserdataType.None;
			handle->value = 0;
		}

		[GeneratedRegex(@"^\[C\] function [\w\.\:\<\>]+ MD\[0x([0-9A-F]+)\]$", RegexOptions.Compiled)]
		private static partial Regex CFunctionLineRegex();
	}
}
