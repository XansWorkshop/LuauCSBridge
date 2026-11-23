
using System;
using System.Collections.Generic;
using System.Dynamic;
using System.Runtime.InteropServices;
using System.Text;

namespace Luau.Native {
#if false
	/*
** String headers for string table
*/
	internal unsafe struct TString {
		// CommonHeader:
		public byte tt;
		public byte marked;
		public byte memcat;
		///////////////
		// 1 byte padding

		public short atom;

		// 2 byte padding

		public TString* next; // next string in the hash table bucket

		public uint hash;
		public uint len;

		public fixed char data[1]; // string data is allocated right after the header
	}

	internal unsafe struct LocVar {
		public TString* varname;
		public int startpc; // first point where variable is active
		public int endpc;   // first point where variable is dead
		public byte reg; // register slot, relative to base, where variable is stored
	};
#endif
#if false
	/*
	using unsafe StkId = TValue*;

	/// <summary>
	/// A union of every Lua value[
	/// </summary>
	[StructLayout(LayoutKind.Explicit, Size = 8)]
	internal unsafe struct Value {

		[FieldOffset(0)]
		public void* gc;

		[FieldOffset(0)]
		public void* p;

		[FieldOffset(0)]
		public double n;

		[FieldOffset(0)]
		public int b;

		[FieldOffset(0)]
		public long l;

		[FieldOffset(0)]
		public fixed float v[2]; // v[0], v[1] live here; v[2] lives in TValue::extra
	}

	internal unsafe struct TValue {
		public Value value;
		public fixed int extra[2]; // LUA_EXTRA_SIZE is LUA_VECTOR_SIZE - 2 which is 4 - 2
		public int tt;
	}
	*/

	/// <summary>
	/// Used to represent a union in the <see cref="CallInfo"/> struct since its layout is automatic.
	/// </summary>
	[StructLayout(LayoutKind.Explicit, Size = 8)]
	internal unsafe struct CallInfoUnion {

		[FieldOffset(0)]
		public void* savedpc;

		[FieldOffset(0)]
		public int errfunc;

	}

	internal unsafe struct CallInfo {
		public void* @base;    // base for this function, StkId
		public void* func;    // function index in the stack, StkId
		public void* top;     // top for this function, StkId
		public void* pr; // Proto*

		public CallInfoUnion union;

		public int nresults;       // expected number of results from this function
		public uint flags; // call frame flags, see LUA_CALLINFO_*

		public int pcrel() {
			size_t pc = (size_t)union.savedpc;
			size_t p = (size_t)pr;
			return (pc) && (pc) != (p)->code ? cast_to(int, (pc) - (p)->code) - 1 : 0;
		}
	}

	// (pc, p) ((pc) && (pc) != (p)->code ? cast_to(int, (pc) - (p)->code) - 1 : 0)

#if false

	/*
	** Tagged Values
	*/

	internal unsafe struct CallInfo {
		public StkId @base;    // base for this function
		public StkId func;    // function index in the stack
		public StkId top;     // top for this function
		Proto* p;

		public CallInfoUnion union;

		public int nresults;       // expected number of results from this function
		public uint flags; // call frame flags, see LUA_CALLINFO_*
	}

	internal unsafe struct lua_State {
		// CommonHeader:
		public byte tt;
		public byte marked;
		public byte memcat;
		///////////////
		public byte status;

		public byte activememcat; // memory category that is used for new GC object allocations

		public bool isactive;   // thread is currently executing, stack may be mutated without barriers
		public bool singlestep; // call debugstep hook after each instruction

		public StkId top;                                        // first free slot in the stack
		public StkId @base;                                       // base of current function
		public void* global;
		public CallInfo* ci;                                     // call info for current function
		public StkId stack_last;                                 // last free slot in the stack
		public StkId stack;                                      // stack base

		public CallInfo* end_ci;                          // points after end of ci array
		public CallInfo* base_ci;                         // array of CallInfo's

		public int stacksize;
		public int size_ci;                               // size of array `base_ci'

		public ushort nCcalls;     // number of nested C calls
		public ushort baseCcalls;  // nested C calls when resuming coroutine

		public int cachedslot;    // when table operations or INDEX/NEWINDEX is invoked from Luau, what is the expected slot for lookup?

		public LuaTable* gt;           // table of globals
		public UpVal* openupval;       // list of open upvalues in this stack
		public void* gclist;

		public TString* namecall; // when invoked from Luau using NAMECALL, what method do we need to invoke?

		public LuaTable* finalizers; // optional table of all the callbacks to run when this thread completes (see coroutine.finally)

		public void* userdata;
	};

#endif
#endif
}
