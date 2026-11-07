using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace Luau.Native {

	/// <summary>
	/// This struct represents userdata as controlled specifically by C#. In Luau, userdata is just a block of memory.
	/// We need structure to that memory. This provides it.
	/// <para/>
	/// Note that this cannot be used to read a userdata value.
	/// </summary>
	[StructLayout(LayoutKind.Explicit, Pack = 4)]
	public struct UserdataHandle {

		/// <summary>
		/// Indicates what kind of data is stored here.
		/// </summary>
		[FieldOffset(0)]
		internal UserdataType type;

		/// <summary>
		/// The numeric pointer representing this userdata.
		/// </summary>
		[FieldOffset(4)]
		internal ssize_t value;

		/// <summary>
		/// This constructs a <see cref="UserdataType.TinyUnmanagedMemory"/>
		/// </summary>
		internal unsafe UserdataHandle(ReadOnlySpan<byte> structure) {
			if (structure.Length != sizeof(ssize_t)) {
				Span<byte> dst = stackalloc byte[sizeof(ssize_t)];
				structure.CopyTo(dst);
				value = MemoryMarshal.Read<ssize_t>(dst);
			} else {
				value = MemoryMarshal.Read<ssize_t>(structure);
			}
		}

		/// <summary>
		/// This constructs an <see cref="UserdataType.UnmanagedMemory"/>
		/// </summary>
		internal unsafe UserdataHandle(void* unmanagedMemory) {
			type = UserdataType.UnmanagedMemory;
			value = (ssize_t)unmanagedMemory;
		}

		/// <summary>
		/// This constructs a <see cref="UserdataType.GCHandle"/>
		/// </summary>
		internal UserdataHandle(GCHandle gcHandle) {
			type = UserdataType.GCHandle;
			value = GCHandle.ToIntPtr(gcHandle);
		}

	}

	/// <summary>
	/// Used in <see cref="UserdataHandle.Type"/>, this indicates how the userdata is stored.
	/// </summary>
	internal enum UserdataType : int {

		/// <summary>
		/// This userdata is not any type in particular.
		/// </summary>
		None,

		/// <summary>
		/// The userdata contains a <see cref="System.Runtime.InteropServices.GCHandle"/>.
		/// This is used to store an instance of a known Luau-compatible C# type.
		/// </summary>
		GCHandle,

		/// <summary>
		/// The userdata contains a pointer to a block of unmanaged memory. 
		/// This is used by unmanaged struct types.
		/// </summary>
		UnmanagedMemory,

		/// <summary>
		/// The userdata represents a block of unmanaged memory smaller than or equal to <see cref="size_t"/> in size. 
		/// It is stored in the <see cref="UserdataHandle.value"/> field itself as a literal, rather than as a pointer.
		/// </summary>
		TinyUnmanagedMemory,

	}
}
