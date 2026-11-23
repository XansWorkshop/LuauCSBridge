using System;
using System.Collections.Generic;
using System.Text;

using Luau.API.Compiler;

namespace Luau.Native {

	internal unsafe struct LuaCompileOptions {
		/// <summary>
		/// See <see cref="OptimizationLevel"/>
		/// </summary>
		public int optimizationLevel; // default=1

		/// <summary>
		/// See <see cref="DebuggingLevel"/>
		/// </summary>
		public int debugLevel; // default=1

		/// <summary>
		/// See <see cref="TypeInfoLevel"/>
		/// </summary>
		public int typeInfoLevel; // default=0

		/// <summary>
		/// 0 - no code coverage support
		/// 1 - statement coverage
		/// 2 - statement and expression coverage (verbose)
		/// </summary>
		public int coverageLevel; // default=0

		/// <summary>
		/// Alternative global builtin to construct vectors, in addition to default builtin 'vector.create'
		/// </summary>
		/// <remarks>
		/// n.b. Somewhat unclear documentation, as far as I understand, this should be just the library name like "Vector4",
		/// despite the existence of <see cref="vectorType"/> (though I believe this is the name of the type checker's type)
		/// </remarks>
		public byte* vectorLib;

		/// <summary>
		/// The name of an alternative function used to construct vectors. 
		/// </summary>
		/// <remarks>
		/// n.b. Somewhat unclear documentation, as far as I understand, this should be just the constructor name like "new".
		/// </remarks>
		public byte* vectorCtor;

		/// <summary>
		/// Alternative vector type name for type tables, in addition to default type 'vector'
		/// </summary>
		/// <remarks>
		/// n.b. Somewhat unclear documentation, as far as I understand, this is the name of the type as it is to the type checker.
		/// </remarks>
		public byte* vectorType;

		/// <summary>
		/// 0 if 32 bit, 1 if 64 bit.
		/// </summary>
		public int vectorPrecision; // default=0

		/// <summary>
		/// Null-terminated array of global names that are mutable; disables the import optimization for fields accessed through these
		/// </summary>
		public byte** mutableGlobals;

		/// <summary>
		/// Null-terminated array of userdata type names that will be included in the type information.
		/// <para/>
		/// <strong>NOTE:</strong> This corresponds to <see cref="BytecodeType.TaggedUserdataBase"/>. This means there are only 32 slots
		/// for custom names!
		/// </summary>
		public byte** userdataTypes;

		/// <summary>
		/// Null-terminated array of names of globals which act as libraries and have members with known type and/or constant value
		/// when an import of one of these libraries is accessed, callbacks below will be called to receive that information
		/// </summary>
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

		/// <summary>
		/// Null-terminated array of library functions that should not be compiled into a built-in fastcall ("name" "lib.name")
		/// </summary>
		public byte** disabledBuiltins;
	}
}
