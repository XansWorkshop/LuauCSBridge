using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

using Godot;

namespace Luau.Interop {

	/// <summary>
	/// Represents a Lua <c>userdata</c> which stores a <see cref="Variant"/> directly in its memory. This should not be used directly,
	/// because its type information is stored separately as part of the Lua state.
	/// </summary>

	[StructLayout(LayoutKind.Sequential)]
	internal readonly struct VariantUserdata {

		private readonly ulong _v0;
		private readonly ulong _v1;
		private readonly ulong _v2;
		private readonly ulong _v3;
		private readonly ulong _v4;
		private readonly ulong _v5;
		private readonly ulong _v6;
		private readonly ulong _v7;

		// Only really used in double precision setups.
		private readonly ulong _v8;
		private readonly ulong _v9;
		private readonly ulong _vA;
		private readonly ulong _vB;
		private readonly ulong _vC;
		private readonly ulong _vD;
		private readonly ulong _vE;
		private readonly ulong _vF;

		internal VariantUserdata(Variant value) {
			Span<byte> thisBytes = MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref this, 1));
			switch (value.VariantType) {
				case < 0 or >= Variant.Type.Max:
					throw new ArgumentOutOfRangeException(nameof(value));
				case Variant.Type.String or Variant.Type.StringName:
					throw new InvalidOperationException("Strings are natively supported in Lua. Do not try to use a variant for this!");
				case Variant.Type.NodePath:
					throw new InvalidOperationException("NodePath should be encoded to a string value.");
				case Variant.Type.Object:
					throw new InvalidOperationException("Objects should be stored as their managed type.");
				case Variant.Type.Dictionary or >= Variant.Type.Array:
					throw new InvalidOperationException("Dictionaries and Arrays should be stored as their managed type.");
				case Variant.Type.Callable:
					throw new InvalidOperationException("Callables should be encoded as C Functions");
				case Variant.Type.Signal:
					throw new InvalidOperationException("Signals cannot be encoded into Lua.");

				case Variant.Type.Nil:
					return;
				case Variant.Type.Bool:
					_v0 = (bool)value ? 1UL : 0UL;
					return;
				case Variant.Type.Int:
					_v0 = (ulong)value;
					return;
				case Variant.Type.Float:
					_v0 = BitConverter.DoubleToUInt64Bits((double)value);
					return;
				case Variant.Type.Vector2:
					MemoryMarshal.Write(thisBytes, (Vector2)value);
					return;
				case Variant.Type.Vector2I:
					MemoryMarshal.Write(thisBytes, (Vector2I)value);
					return;
				case Variant.Type.Rect2:
					MemoryMarshal.Write(thisBytes, (Rect2)value);
					return;
				case Variant.Type.Rect2I:
					MemoryMarshal.Write(thisBytes, (Rect2I)value);
					return;
				case Variant.Type.Vector3:
					MemoryMarshal.Write(thisBytes, (Vector3)value);
					return;
				case Variant.Type.Vector3I:
					MemoryMarshal.Write(thisBytes, (Vector3I)value);
					return;
				case Variant.Type.Transform2D:
					MemoryMarshal.Write(thisBytes, (Transform2D)value);
					return;
				case Variant.Type.Vector4:
					MemoryMarshal.Write(thisBytes, (Vector4)value);
					return;
				case Variant.Type.Vector4I:
					MemoryMarshal.Write(thisBytes, (Vector4I)value);
					return;
				case Variant.Type.Plane:
					MemoryMarshal.Write(thisBytes, (Plane)value);
					return;
				case Variant.Type.Quaternion:
					MemoryMarshal.Write(thisBytes, (Quaternion)value);
					return;
				case Variant.Type.Aabb:
					MemoryMarshal.Write(thisBytes, (Aabb)value);
					return;
				case Variant.Type.Basis:
					MemoryMarshal.Write(thisBytes, (Basis)value);
					return;
				case Variant.Type.Transform3D:
					MemoryMarshal.Write(thisBytes, (Transform3D)value);
					return;
				case Variant.Type.Projection:
					MemoryMarshal.Write(thisBytes, (Projection)value);
					return;
				case Variant.Type.Color:
					MemoryMarshal.Write(thisBytes, (Color)value);
					return;
				case Variant.Type.Rid:
					MemoryMarshal.Write(thisBytes, (Rid)value);
					return;
			}
		}


	}
}
