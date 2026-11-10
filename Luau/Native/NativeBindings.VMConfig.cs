using System;
using System.Collections.Generic;
using System.Text;

namespace Luau.Native {

	internal unsafe struct lua_CompileOptions {
		// 0 - no optimization
		// 1 - baseline optimization level that doesn't prevent debuggability
		// 2 - includes optimizations that harm debuggability such as inlining
		public int optimizationLevel; // default=1

		// 0 - no debugging support
		// 1 - line info & function names only; sufficient for backtraces
		// 2 - full debug info with local & upvalue names; necessary for debugger
		public int debugLevel; // default=1

		// type information is used to guide native code generation decisions
		// information includes testable types for function arguments, locals, upvalues and some temporaries
		// 0 - generate for native modules
		// 1 - generate for all modules
		public int typeInfoLevel; // default=0

		// 0 - no code coverage support
		// 1 - statement coverage
		// 2 - statement and expression coverage (verbose)
		public int coverageLevel; // default=0

		// alternative global builtin to construct vectors, in addition to default builtin 'vector.create'
		public byte* vectorLib;

		public byte* vectorCtor;

		// alternative vector type name for type tables, in addition to default type 'vector'
		public byte* vectorType;

		// 0 - 32-bit float vector components
		// 1 - 64-bit double vector components
		public int vectorPrecision; // default=0

		// null-terminated array of global names that are mutable; disables the import optimization for fields accessed through these
		public byte** mutableGlobals;

		// null-terminated array of userdata type names that will be included in the type information
		public byte** userdataTypes;

		// null-terminated array of names of globals which act as libraries and have members with known type and/or constant value
		// when an import of one of these libraries is accessed, callbacks below will be called to receive that information
		public byte** librariesWithKnownMembers;

		/// <summary>
		/// Resolves the type of a member from <see cref="librariesWithKnownMembers"/>.
		/// <para/>
		/// Parameters: library (const char*), member (const char*)
		/// Returns: see LuauBytecodeType enum in C++
		/// </summary>
		public delegate* unmanaged<byte*, byte*, int> libraryMemberTypeCb;

		/// <summary>
		/// Setup a value of a constant for a global library member.
		/// Use luau_set_compile_constant_* set of functions for values
		/// </summary>
		public delegate* unmanaged<byte*, byte*, void**, void> libraryMemberConstantCb;

		// null-terminated array of library functions that should not be compiled into a built-in fastcall ("name" "lib.name")
		public byte** disabledBuiltins;
	}
}
