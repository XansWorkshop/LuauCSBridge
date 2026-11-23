using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace Luau.Implementation.Wrapper {

	/// <summary>
	/// Some helpers for reading unmanaged memory and boxing it.
	/// </summary>
	internal static class UnmanagedHacks {

		private static readonly MethodInfo UNSAFE_SIZEOF = typeof(Unsafe).GetMethod("SizeOf", 1, [])!;

		private static readonly MethodInfo IS_REF_OR_CONTAINS_REFS = typeof(RuntimeHelpers).GetMethod("IsReferenceOrContainsReferences", 1, [])!;

		private static readonly MethodInfo SELF_READ = typeof(UnmanagedHacks).GetMethod(nameof(ReadImpl), BindingFlags.Static | BindingFlags.NonPublic)!;
				
		/// <summary>
		/// Calls <see cref="Unsafe.SizeOf{T}"/> on an arbitrary type. This is very slow!
		/// </summary>
		/// <param name="type"></param>
		/// <returns></returns>
		public static int SizeOf(Type type) {
			return (int)UNSAFE_SIZEOF.MakeGenericMethod(type).Invoke(null, null)!;
		}
		
		/// <summary>
		/// The same as <see cref="Unsafe.As{TFrom, TTo}(ref TFrom)"/> but this does not require the first parameter to be a reference.
		/// This does have performance implications with respect to struct copying, so try to use this only on small types.
		/// </summary>
		/// <typeparam name="TFrom"></typeparam>
		/// <typeparam name="TTo"></typeparam>
		/// <param name="from"></param>
		/// <returns></returns>
		public static TTo As<TFrom, TTo>(TFrom from) where TTo : allows ref struct {
			return Unsafe.As<TFrom, TTo>(ref from);
		}

		/// <summary>
		/// Used primarily as syntactic sugar around the <c>(T)(object)value</c> pattern.
		/// </summary>
		/// <typeparam name="TTo"></typeparam>
		/// <param name="from"></param>
		/// <returns></returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public static TTo? ObjectAs<TTo>(object? from) {
			return (TTo?)from;
		}

		/// <summary>
		/// Calls <see cref="RuntimeHelpers.IsReferenceOrContainsReferences{T}"/> on an arbitrary type. This is very slow!
		/// </summary>
		/// <param name="type"></param>
		/// <returns></returns>
		public static bool IsReferenceOrContainsReferences(Type type) {
			return (bool)IS_REF_OR_CONTAINS_REFS.MakeGenericMethod(type).Invoke(null, null)!;
		}

		/// <summary>
		/// Uses <see cref="MemoryMarshal.Read{T}(ReadOnlySpan{byte})"/> but boxes the return value and returns the box.
		/// </summary>
		/// <param name="type"></param>
		/// <param name="data"></param>
		/// <returns></returns>
		public static object Read(Type type, ReadOnlySpan<byte> data) {
			return SELF_READ.MakeGenericMethod(type).Invoke(null, [data.ToArray()])!;
		}

		/// <summary>
		/// Uses <see cref="MemoryMarshal.Read{T}(ReadOnlySpan{byte})"/> but boxes the return value and returns the box.
		/// </summary>
		/// <param name="type"></param>
		/// <param name="data"></param>
		/// <returns></returns>
		public static object Read(Type type, byte[] data) {
			return SELF_READ.MakeGenericMethod(type).Invoke(null, [data])!;
		}


		/// <summary>
		/// Uses <see cref="MemoryMarshal.Read{T}(ReadOnlySpan{byte})"/>, but permits any generic type (the constraint
		/// is checked at runtime).
		/// </summary>
		/// <param name="data"></param>
		/// <returns></returns>
		public static T Read<T>(ReadOnlySpan<byte> data) {
			return (T)SELF_READ.MakeGenericMethod(typeof(T)).Invoke(null, [data.ToArray()])!;
		}

		/// <summary>
		/// Uses <see cref="MemoryMarshal.Read{T}(ReadOnlySpan{byte})"/>, but permits any generic type (the constraint
		/// is checked at runtime).
		/// </summary>
		/// <param name="data"></param>
		/// <returns></returns>
		public static T Read<T>(byte[] data) {
			return (T)SELF_READ.MakeGenericMethod(typeof(T)).Invoke(null, [data])!;
		}

		private static T ReadImpl<T>(byte[] buffer) where T : unmanaged {
			return MemoryMarshal.Read<T>(buffer);
		}
	}
}
