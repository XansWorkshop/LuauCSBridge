using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;

using Luau.API;
using Luau.API.Compiler;
using Luau.Native;

namespace Luau.Implementation.Libraries {

	/// <summary>
	/// Represents the bit64 library.
	/// </summary>
	internal static unsafe class BitLibraries {

		internal static readonly OptimizedLibrary BIT64_LIBRARY = new BitLibrary("bit64");

		internal static void CreateLibraryTable(LuauState state) {
			state.NewTable(0, 15);

			state.PushCFunctionPtr(&ARShift, "arshift", 0);
			state.RawSetField(-2, "arshift");

			state.PushCFunctionPtr(&BAnd, "band", 0);
			state.RawSetField(-2, "band");

			state.PushCFunctionPtr(&BNot, "bnot", 0);
			state.RawSetField(-2, "bnot");

			state.PushCFunctionPtr(&BOr, "bor", 0);
			state.RawSetField(-2, "bor");

			state.PushCFunctionPtr(&BTest, "btest", 0);
			state.RawSetField(-2, "btest");

			state.PushCFunctionPtr(&BXor, "bxor", 0);
			state.RawSetField(-2, "bxor");

			state.PushCFunctionPtr(&ByteSwap, "byteswap", 0);
			state.RawSetField(-2, "byteswap");

			state.PushCFunctionPtr(&CountLZ, "countlz", 0);
			state.RawSetField(-2, "countlz");

			state.PushCFunctionPtr(&CountRZ, "countrz", 0);
			state.RawSetField(-2, "countrz");

			state.PushCFunctionPtr(&Extract, "extract", 0);
			state.RawSetField(-2, "extract");

			state.PushCFunctionPtr(&Replace, "replace", 0);
			state.RawSetField(-2, "replace");

			state.PushCFunctionPtr(&LRotate, "lrotate", 0);
			state.RawSetField(-2, "lrotate");

			state.PushCFunctionPtr(&LShift, "lshift", 0);
			state.RawSetField(-2, "lshift");

			state.PushCFunctionPtr(&RRotate, "rrotate", 0);
			state.RawSetField(-2, "rrotate");

			state.PushCFunctionPtr(&RShift, "rshift", 0);
			state.RawSetField(-2, "rshift");

			state.SetTableReadOnly(-1, true);
		}

		private static long LongOrThrow(LuauState state, int index, string parameterName) {
			LuauType type = state.TypeOf(index);
			if (type == LuauType.Integer) return state.ToIntegerExplicit(index);
			if (type == LuauType.Number) return (long)state.ToNumberExplicit(index);
			return state.Error($"Invalid type for parameter '{parameterName}' (expected integer, got {state.RichTypeNameOf(index)}).");
		}

		[UnmanagedCallersOnly]
		private static int ARShift(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				long value = LongOrThrow(state, 1, "x");
				long shift = LongOrThrow(state, 2, "disp");
				if (shift < 0) return state.Error("Parameter 'disp' is out of range. It must be greater than or equal to zero.");
				if (shift == 0) {
					state.Pop(); // Free up a stack slot so we don't need checkstack
					state.PushInteger(value);
					return 1;
				}
				shift = long.Min(shift, 64);
				state.Pop(); // Free up a stack slot so we don't need checkstack
				state.PushInteger(value >> (int)shift);
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static int BAnd(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				int top = state.GetTop();
				if (top == 0) {
					state.Pop(); // Free up a stack slot so we don't need checkstack
					state.PushInteger(0);
					return 1;
				}
				long initial = LongOrThrow(state, 1, "numbers...[1]");
				for (int i = 2; i <= top; i++) {
					initial &= LongOrThrow(state, 2, "numbers...[2]");
				}
				state.Pop(); // Free up a stack slot so we don't need checkstack
				state.PushInteger(initial);
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static int BNot(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				long value = LongOrThrow(state, 1, "x");
				state.Pop(); // Free up a stack slot so we don't need checkstack
				state.PushInteger(~value);
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static int BOr(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				int top = state.GetTop();
				if (top == 0) {
					state.Pop(); // Free up a stack slot so we don't need checkstack
					state.PushInteger(0);
					return 1;
				}
				long initial = LongOrThrow(state, 1, "numbers...[1]");
				for (int i = 2; i <= top; i++) {
					initial |= LongOrThrow(state, 2, "numbers...[2]");
				}
				state.Pop(); // Free up a stack slot so we don't need checkstack
				state.PushInteger(initial);
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static int BTest(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				int top = state.GetTop();
				if (top == 0) {
					state.Pop(); // Free up a stack slot so we don't need checkstack
					state.PushInteger(0);
					return 1;
				}
				long initial = LongOrThrow(state, 1, "numbers...[1]");
				for (int i = 2; i <= top; i++) {
					initial &= LongOrThrow(state, 2, "numbers...[2]");
				}
				state.Pop(); // Free up a stack slot so we don't need checkstack
				state.PushBoolean(initial != 0);
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static int BXor(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				int top = state.GetTop();
				if (top == 0) {
					state.Pop(); // Free up a stack slot so we don't need checkstack
					state.PushInteger(0);
					return 1;
				}
				long initial = LongOrThrow(state, 1, "numbers...[1]");
				for (int i = 2; i <= top; i++) {
					initial ^= LongOrThrow(state, 2, "numbers...[2]");
				}
				state.Pop(); // Free up a stack slot so we don't need checkstack
				state.PushInteger(initial);
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static int ByteSwap(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				long value = LongOrThrow(state, 1, "x");
				state.Pop(); // Free up a stack slot so we don't need checkstack
				state.PushInteger(BinaryPrimitives.ReverseEndianness(value));
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static int CountLZ(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				long value = LongOrThrow(state, 1, "n");
				state.Pop(); // Free up a stack slot so we don't need checkstack
				state.PushInteger(long.LeadingZeroCount(value));
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static int CountRZ(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				long value = LongOrThrow(state, 1, "n");
				state.Pop(); // Free up a stack slot so we don't need checkstack
				state.PushInteger(long.TrailingZeroCount(value));
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static int Extract(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				long value = LongOrThrow(state, 1, "n");
				long field = LongOrThrow(state, 2, "field");
				long width = LongOrThrow(state, 3, "width");
				if (field < 0 || field > 63) return state.Error("Parameter 'field' is out of range. It must be in the range [0, 63].");
				if (width < 0 || width > (64 - field)) return state.Error("Parameter 'width' is out of range. It must be in the range [0, 64 - field].");
				state.Pop(); // Free up a stack slot so we don't need checkstack
				state.PushInteger((value >>> (int)field) & ((1 << (int)width) - 1));
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static int Replace(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				long value = LongOrThrow(state, 1, "n");
				long replacement = LongOrThrow(state, 2, "v");
				long field = LongOrThrow(state, 3, "field");
				long width = LongOrThrow(state, 4, "width");
				if (field < 0 || field > 63) return state.Error("Parameter 'field' is out of range. It must be in the range [0, 63].");
				if (width < 0 || width > (64 - field)) return state.Error("Parameter 'width' is out of range. It must be in the range [0, 64 - field].");

				int ifield = (int)field;
				int iwidth = (int)width;

				long mask = ((1 << iwidth) - 1);
				replacement &= mask;
				replacement <<= ifield; // Shift the replacement bits up to the field.
				mask <<= ifield; // Shift the mask up to the relevant bits.
				value &= ~mask; // Remove those bits from the value.
				state.Pop(); // Free up a stack slot so we don't need checkstack
				state.PushInteger(value | replacement);
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static int LRotate(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				long value = LongOrThrow(state, 1, "x");
				long shift = LongOrThrow(state, 2, "disp");
				if (shift < 0) return state.Error("Parameter 'disp' is out of range. It must be greater than or equal to zero.");
				if (shift == 0) {
					state.Pop(); // Free up a stack slot so we don't need checkstack
					state.PushInteger(value);
					return 1;
				}
				state.Pop(); // Free up a stack slot so we don't need checkstack
				state.PushInteger(long.RotateLeft(value, checked((int)shift)));
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static int LShift(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				long value = LongOrThrow(state, 1, "x");
				long shift = LongOrThrow(state, 2, "disp");
				if (shift < 0) return state.Error("Parameter 'disp' is out of range. It must be greater than or equal to zero.");
				if (shift == 0) {
					state.Pop(); // Free up a stack slot so we don't need checkstack
					state.PushInteger(value);
					return 1;
				}
				shift = long.Min(shift, 64);
				state.Pop(); // Free up a stack slot so we don't need checkstack
				state.PushInteger(value << (int)shift);
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static int RRotate(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				long value = LongOrThrow(state, 1, "x");
				long shift = LongOrThrow(state, 2, "disp");
				if (shift < 0) return state.Error("Parameter 'disp' is out of range. It must be greater than or equal to zero.");
				if (shift == 0) {
					state.Pop(); // Free up a stack slot so we don't need checkstack
					state.PushInteger(value);
					return 1;
				}
				state.Pop(); // Free up a stack slot so we don't need checkstack
				state.PushInteger(long.RotateRight(value, checked((int)shift)));
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static int RShift(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				long value = LongOrThrow(state, 1, "x");
				long shift = LongOrThrow(state, 2, "disp");
				if (shift < 0) return state.Error("Parameter 'disp' is out of range. It must be greater than or equal to zero.");
				if (shift == 0) {
					state.Pop(); // Free up a stack slot so we don't need checkstack
					state.PushInteger(value);
					return 1;
				}
				shift = long.Min(shift, 64);
				state.Pop(); // Free up a stack slot so we don't need checkstack
				state.PushInteger(value >>> (int)shift);
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		private sealed class BitLibrary : OptimizedLibrary {
			public override string Name { get; }

			public BitLibrary(string name) {
				Name = name;
			}

			protected internal override BytecodeType TypeOfMember(string memberName) {
				switch (memberName) {
					case "arshift":
					case "band":
					case "bnot":
					case "bor":
					case "btest":
					case "bxor":
					case "byteswap":
					case "countlz":
					case "countrz":
					case "extract":
					case "replace":
					case "lrotate":
					case "lshift":
					case "rrotate":
					case "rshift":
						return BytecodeType.Function;
					default:
						return BytecodeType.Nil;
				}
			}

			protected internal override void DeclareConstant(string memberName, BytecodeConstantHandle constant) { }
		}
	}
}
