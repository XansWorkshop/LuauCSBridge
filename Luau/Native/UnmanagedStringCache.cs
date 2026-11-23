using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace Luau.Native {

	/// <summary>
	/// A cache of strings mapped to their unmanaged counterparts, which must be kept alive for the duration of the program in cases where
	/// Luau uses the pointer directly, rather than copying the value.
	/// </summary>
	internal static unsafe class UnmanagedStringCache {

		/// <summary>
		/// Pro Tip:
		/// Freeing this memory will cause access violations. Do not clear this dictionary as a "memory optimization",
		/// lest you wish to "optimize" your ability to break everything spectacularly. You have been warned.
		/// </summary>
		private static readonly Dictionary<string, (nuint ptr, nuint length)> STRING_LUAU_POINTER_CACHE = [];

		/// <summary>
		/// Returns a new or cached pointer to the provided <paramref name="text"/>'s UTF-8 bytes. Includes its null terminator. The length does
		/// not include it, however.
		/// </summary>
		/// <param name="text">The text to get the pointer to.</param>
		/// <returns></returns>
		internal static (nuint ptr, nuint length) GetUnmanagedIntern(string text) {
			if (!STRING_LUAU_POINTER_CACHE.TryGetValue(text, out (nuint ptr, nuint length) data)) {
				byte[] buffer = Encoding.UTF8.GetBytes(text);
				fixed (byte* stringBytes = &buffer[0]) {
					size_t length = (size_t)buffer.Length;
					byte* memory = (byte*)NativeMemory.AlignedAlloc(length + 1, (size_t)sizeof(size_t));
					NativeMemory.Copy(stringBytes, memory, length);
					memory[length] = 0; // Null terminator
					data = (
						(size_t)memory,
						length
					);
					STRING_LUAU_POINTER_CACHE[text] = data;
				}
			}
			return data;
		}

		/// <summary>
		/// Returns a new or cached pointer to the provided <paramref name="text"/>'s UTF-8 bytes. Includes its null terminator.
		/// </summary>
		/// <param name="text">The text to get the pointer to.</param>
		/// <returns></returns>
		internal static byte* GetUnmanagedInternPtr(string text) {
			return (byte*)GetUnmanagedIntern(text).ptr;
		}

	}
}
