using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace Luau.Interop.Wrapper {

	/// <summary>
	/// Some helpers for reading unmanaged memory and boxing it.
	/// </summary>
	internal static class UnmanagedHacks {

		private static readonly MethodInfo UNSAFE_SIZEOF = typeof(Unsafe).GetMethod("SizeOf", 1, [])!;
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
