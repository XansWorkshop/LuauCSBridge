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
	[StructLayout(LayoutKind.Explicit)]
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
		internal nint value;

		/*

		[FieldOffset(12)]
		internal char debug0;

		[FieldOffset(13)]
		internal char debug1;

		[FieldOffset(14)]
		internal char debug2;

		[FieldOffset(15)]
		internal char debug3;
		*/

		internal unsafe UserdataHandle(void* unmanagedMemory) {
			/*
			debug0 = 'H';
			debug1 = 'e';
			debug2 = 'y';
			debug3 = '!';
			*/
			type = UserdataType.UnmanagedMemory;
			value = (nint)unmanagedMemory;
		}

		internal UserdataHandle(GCHandle gcHandle) {
			/*
			debug0 = 'H';
			debug1 = 'e';
			debug2 = 'y';
			debug3 = '!';
			*/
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
		/// The userdata contains a pointer to a block of unmanaged memory. 
		/// This is used by unmanaged struct types.
		/// </summary>
		UnmanagedMemory,

		/// <summary>
		/// The userdata contains a <see cref="System.Runtime.InteropServices.GCHandle"/>.
		/// This is used to store an instance of a known Luau-compatible C# type.
		/// </summary>
		GCHandle

	}
}
