global using size_t = nuint;
global using ssize_t = nint;

#if REAL_T_IS_DOUBLE
global using real_t = double;
#else
global using real_t = float;
#endif

#if USE_SAFE_ALTERNATIVES_FOR_ILVERIFY
global using LUAU_C_FUNCTION = Luau.Delegates.SafeLuauCFunction;
#else
global using LUAU_C_FUNCTION = Luau.Delegates.LuauFunction;
#endif

#if GENERATE_DEBUGGING_ASSEMBLY
using System.Runtime.CompilerServices;
[assembly: InternalsVisibleTo("LuauBindingCode")]
#endif

#if USE_SAFE_ALTERNATIVES_FOR_ILVERIFY && !GENERATE_DEBUGGING_ASSEMBLY
#error USE_SAFE_ALTERNATIVES_FOR_ILVERIFY is defined, but GENERATE_DEBUGGING_ASSEMBLY is not, meaning that safe alternatives are being used for no reason (you can't ILVerify an assembly that doesn't exist!)
#endif
