using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

using Luau.Implementation.Libraries;
using Luau.Implementation.Wrapper.TypeManagement;
using Luau.Native;

namespace Luau.API.Compiler {

	/// <summary>
	/// Options that change how the Luau compiler works as well as the information it has available to it.
	/// <para/>
	/// <strong>This type allocates unmanaged memory that is not cleaned until program exit.</strong> If possible, try to use
	/// a shared <see cref="CompilerOptions"/> instance.
	/// </summary>
	public sealed class CompilerOptions {

		private static readonly unsafe byte** USERDATA_NAMES = UnmanagedStringArrayCreator.ToUnmanagedStringArray([
			"userdata", 
			LuauTypeStorage.NAME_USERDATA_TAG_CSHARP_INSTANCE,
			LuauTypeStorage.NAME_USERDATA_TAG_TYPE_WRAPPER
		]);

		private static readonly ImmutableArray<OptimizedLibrary> BUILT_IN_LIBRARIES = [
			BitLibraries.BIT64_LIBRARY
		];

		/// <summary>
		/// The amount of optimization applied to the compiled bytecode.
		/// </summary>
		/// <value>
		/// Default: <see cref="OptimizationLevel.Standard"/>
		/// </value>
		public OptimizationLevel OptimizationLevel {
			get;
			set {
				if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
				field = value;
			}
		} = OptimizationLevel.Standard;

		/// <summary>
		/// The amount of information retained for debugging.
		/// </summary>
		/// <value>
		/// Default: <see cref="DebuggingLevel.Tracebacks"/>
		/// </value>
		public DebuggingLevel DebugLevel {
			get;
			set {
				if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
				field = value;
			}
		} = DebuggingLevel.Tracebacks;

		/// <summary>
		/// Type information is used to guide native code generation decisions.
		/// Information includes testable types for function arguments, locals, upvalues, and some temporaries.
		/// <para/>
		/// By including all modules, code can be generated more efficiently.
		/// </summary>
		/// <value>
		/// Default: <see cref="TypeInfoLevel.NativeModules"/>
		/// </value>
		public TypeInfoLevel TypeInfoLevel {
			get;
			set {
				if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
				field = value;
			}
		} = TypeInfoLevel.NativeModules;

		/// <summary>
		/// Stores zero or more <see cref="OptimizedLibrary"/> instances, which represent global library tables that can be optimized in to Luau fast-calls,
		/// wherein referencing the library member i.e. <c>library.someFunction(...)</c> is optimized into a direct call rather than a global lookup + table lookup.
		/// </summary>
		public ImmutableArray<OptimizedLibrary> OptimizedLibraries { get; set; }

		/// <summary>
		/// An array of names for built-in library members to not compile into a fast call. These can still be overridden as globals.
		/// This just skips the fast-call optimizer stage, intended for use when the member is not constant. This can either be a name
		/// of a global (like "tonumber") or the name of a library member (like "math.min").
		/// </summary>
		public ImmutableArray<string> DisabledBuiltins { get; set; }

		/// <summary>
		/// An array of names for built-in global library tables that are mutable. By default, Luau's library tables (<c>math</c>, <c>string</c>,
		/// <c>table</c>, <c>bit32</c>, etc etc) are <em>immutable</em> (read-only).
		/// <para/>
		/// Note: You do not need to include the names of any <see cref="OptimizedLibraries"/>, which handle this for you.
		/// </summary>
		public ImmutableArray<string> MutableGlobals { get; set; }

		/// <summary>
		/// Convert this into the native struct for compiler options.
		/// </summary>
		/// <returns></returns>
		internal unsafe LuaCompileOptions ToCompileOptions() {
			if (_cachedCompileOptions == null) {
				LuaCompileOptions options = new LuaCompileOptions {
					optimizationLevel = (int)OptimizationLevel,
					debugLevel = (int)DebugLevel,
					coverageLevel = 0,
					vectorPrecision = LuauState.LUAU_VECTORS_DOUBLE_PRECISION ? 1 : 0,
					vectorType = UnmanagedStringCache.GetUnmanagedInternPtr("Vector4"),
					vectorCtor = UnmanagedStringCache.GetUnmanagedInternPtr("new"),
					vectorLib = UnmanagedStringCache.GetUnmanagedInternPtr("Vector4"),
					userdataTypes = USERDATA_NAMES
				};

				IEnumerable<string> disabledBuiltins = LuauState.AllowEnvironmentAccess ? [] : ["getfenv", "setfenv"];

				if (!DisabledBuiltins.IsDefault) disabledBuiltins = disabledBuiltins.Concat(DisabledBuiltins);
				options.disabledBuiltins = UnmanagedStringArrayCreator.ToUnmanagedStringArray(disabledBuiltins);

				IEnumerable<OptimizedLibrary> optimizedLibraries = BUILT_IN_LIBRARIES;
				if (!OptimizedLibraries.IsDefault) optimizedLibraries = optimizedLibraries.Concat(OptimizedLibraries);

				IEnumerable<string> mutableLibraries = OptimizedLibraries.Where(static lib => !lib.MakeReadOnly).Select(static lib => lib.Name);
				IEnumerable<string> availableLibraries = OptimizedLibraries.Select(static lib => lib.Name);

				if (!MutableGlobals.IsDefault) mutableLibraries = mutableLibraries.Concat(MutableGlobals);
				options.mutableGlobals = UnmanagedStringArrayCreator.ToUnmanagedStringArray(mutableLibraries);
				options.librariesWithKnownMembers = UnmanagedStringArrayCreator.ToUnmanagedStringArray(availableLibraries);
					
				(size_t getType, size_t prepareConstant) = GetLibraryCallbacks(optimizedLibraries);
				options.libraryMemberTypeCb = (delegate* unmanaged<byte*, byte*, int>)getType;
				options.libraryMemberConstantCb = (delegate* unmanaged<byte*, byte*, void**, void>)prepareConstant;

				_cachedCompileOptions = options;
			}
			return _cachedCompileOptions.Value;
		}

		private LuaCompileOptions? _cachedCompileOptions;

		private unsafe (size_t getType, size_t prepareConstant) GetLibraryCallbacks(IEnumerable<OptimizedLibrary> optimizedLibraries) {
			// This needs to be made local and used in a closure so edits made after compilation don't retroactively apply.
			Dictionary<string, OptimizedLibrary> libraries = [];
			foreach (OptimizedLibrary library in optimizedLibraries) {
				libraries.Add(library.Name, library);
			}

			BytecodeType _getBytecodeTypeUnmanaged(byte* libraryBytes, byte* memberBytes) {
				string library = Marshal.PtrToStringUTF8((ssize_t)libraryBytes)!;
				string member = Marshal.PtrToStringUTF8((ssize_t)memberBytes)!;
				if (libraries.TryGetValue(library, out OptimizedLibrary? optLibrary)) {
					return optLibrary.TypeOfMember(member);
				}
				return BytecodeType.Invalid;
			}

			void _setConstantUnmanaged(byte* libraryBytes, byte* memberBytes, void** compileConstant) {
				string library = Marshal.PtrToStringUTF8((ssize_t)libraryBytes)!;
				string member = Marshal.PtrToStringUTF8((ssize_t)memberBytes)!;
				if (libraries.TryGetValue(library, out OptimizedLibrary? optLibrary)) {
					scoped BytecodeConstantHandle constHandle = new BytecodeConstantHandle(compileConstant);
					optLibrary.DeclareConstant(member, constHandle);
				}
			}

			var getBytecodeType = _getBytecodeTypeUnmanaged;
			var setConstant = _setConstantUnmanaged;
			// Yes just leak these. No shits to give. We use this method internally and we need these alive forever.
			_ = GCHandle.Alloc(getBytecodeType);
			_ = GCHandle.Alloc(setConstant);
			return (
				(size_t)Marshal.GetFunctionPointerForDelegate(getBytecodeType),
				(size_t)Marshal.GetFunctionPointerForDelegate(setConstant)
			);
		}

	}
}
