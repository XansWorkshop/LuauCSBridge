using System;
using System.Collections.Generic;
using System.Reflection.Metadata;
using System.Text;

using Luau.Native;

namespace Luau.API {

	/// <summary>
	/// Options that change how the Luau compiler works.
	/// </summary>
	public sealed class LuauCompilerOptions {
		/// <summary>
		/// The amount of optimization applied to the compiled bytecode.
		/// </summary>
		/// <value>
		/// Default: <see cref="LuauOptimizationLevel.Standard"/> (including when <see langword="null"/> in <see cref="LuauState.Compile(string, LuauCompilerOptions?)"/>)
		/// </value>
		public LuauOptimizationLevel OptimizationLevel { 
			get; 
			set {
				if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
				field = value;
			}
		} = LuauOptimizationLevel.Standard;

		/// <summary>
		/// The amount of information retained for debugging.
		/// </summary>
		/// <value>
		/// Default: <see cref="LuauDebuggingLevel.BasicInformation"/> (including when <see langword="null"/> in <see cref="LuauState.Compile(string, LuauCompilerOptions?)"/>)
		/// </value>
		public LuauDebuggingLevel DebugLevel {
			get;
			set {
				if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
				field = value;
			}
		} = LuauDebuggingLevel.BasicInformation;

		/*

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

		*/

		internal lua_CompileOptions ToCompileOptions() {
			return new lua_CompileOptions {
				optimizationLevel = (int)OptimizationLevel,
				debugLevel = (int)DebugLevel
			};
		}
	}

	/// <summary>
	/// Used to configure how the compiler optimizes the Luau bytecode.
	/// </summary>
	public enum LuauOptimizationLevel : int {

		/// <summary>
		/// Do not employ any sort of optimization whatsoever. Not recommended, even for debugging.
		/// </summary>
		None,

		/// <summary>
		/// Perform full optimization, but skip optimizations (like inlining) that would make debugging unfeasible.
		/// </summary>
		Standard,

		/// <summary>
		/// Aggressively optimize without care for keeping the program easily debuggable. Use only when speed is unquestionably paramount.
		/// </summary>
		Aggressive
	}

	/// <summary>
	/// The amount of program data that is retained for debugging.
	/// </summary>
	public enum LuauDebuggingLevel : int {

		/// <summary>
		/// No debugging information is retained. Not even stack traces will function in this mode!
		/// </summary>
		Disabled,

		/// <summary>
		/// Basic debugging information is retained: Line info, and function names. Sufficient for basic backtraces.
		/// </summary>
		BasicInformation,

		/// <summary>
		/// Full debug info is retained, including the names of local variables and the names of upvalues, alongside line numbers and function names.
		/// </summary>
		FullNames,

	}
}
