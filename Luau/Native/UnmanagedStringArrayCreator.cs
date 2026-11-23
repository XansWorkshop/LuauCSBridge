using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Luau.Native {

	/// <summary>
	/// Converts <c><see cref="string"/>[]</c> into <c><see cref="byte"/>**</c> using UTF8 encoding.
	/// </summary>
	internal static unsafe class UnmanagedStringArrayCreator {

		/// <summary>
		/// Converts an enumerable of <see cref="string"/> into a null-terminated <see cref="byte"/>** (which is represented in C++ as
		/// <c>const char**</c>). Null strings are written as zero-length strings.
		/// <para/>
		/// This method operates by allocating a large block of memory. The block starts with an array of memory addresses, to serve as
		/// the result array, and then the actual string literals are allocated in sequence immediately after the array of memory addresses.
		/// This ensures all memory is local and sequential.
		/// </summary>
		/// <param name="strings"></param>
		/// <returns></returns>
		internal static byte** ToUnmanagedStringArray(IEnumerable<string?> strings) {
			using MemoryStream mstr = new MemoryStream(1024);
			using BinaryWriter writer = new BinaryWriter(mstr, Encoding.UTF8, true);
			using BinaryReader reader = new BinaryReader(mstr, Encoding.UTF8, true);
			byte[] tempBuffer = new byte[256];

			// Write the addresses. Just use the temp buffer as a source of zeros.
			size_t addressArrayCount = 0;
			size_t ptrSize = (size_t)sizeof(size_t);
			foreach (string? text in strings) {
				mstr.Write(tempBuffer, 0, (int)ptrSize);
				addressArrayCount++;
			}
			mstr.Write(tempBuffer, 0, (int)ptrSize);
			addressArrayCount++;

			// After all the addresses, put the string literals, then write the offset of each string.
			size_t charOffset = 0;
			size_t stringOrdinal = 0;
			foreach (string? text in strings) {
				int length = 0;
				if (text != null) {
					int necessaryLength = Encoding.UTF8.GetByteCount(text);
					if (necessaryLength > tempBuffer.Length) Array.Resize(ref tempBuffer, necessaryLength);
					length = Encoding.UTF8.GetBytes(text, tempBuffer);
				}

				long oldPos = mstr.Position;
				mstr.Seek((long)(stringOrdinal * ptrSize), SeekOrigin.Begin);
				writer.Write((addressArrayCount * ptrSize) + charOffset);
				charOffset += (size_t)length + 1;
				mstr.Seek(oldPos, SeekOrigin.Begin);

				if (length > 0) mstr.Write(tempBuffer.AsSpan(0, length));
				mstr.WriteByte(0);

				stringOrdinal++;
			}

			void* native = NativeMemory.AlignedAlloc((size_t)mstr.Length, ptrSize);
			// Once unmanaged memory is allocated, add the base address to all strings.
			mstr.Seek(0, SeekOrigin.Begin);
			size_t nativeInt = (size_t)native;
			for (size_t i = 0; i < addressArrayCount - 1; i++) {
				size_t offset;
				if (Environment.Is64BitProcess) {
					offset = (size_t)reader.ReadUInt64();
					mstr.Seek(-8, SeekOrigin.Current);
				} else {
					offset = (size_t)reader.ReadUInt32();
					mstr.Seek(-4, SeekOrigin.Current);
				}
				writer.Write(offset + nativeInt);
			}

			using UnmanagedMemoryStream umstr = new UnmanagedMemoryStream((byte*)native, mstr.Length, mstr.Length, FileAccess.Write);
			mstr.Position = 0;
			mstr.CopyTo(umstr);
			return (byte**)native;
		}

	}
}
