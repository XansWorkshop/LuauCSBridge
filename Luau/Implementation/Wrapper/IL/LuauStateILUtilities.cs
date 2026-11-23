using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;

using Luau.API;

namespace Luau.Implementation.Wrapper.IL {

	/// <summary>
	/// <see cref="ILGenerator"/> utilities designed for wrapping methods to be provided to Luau as a C closure.
	/// </summary>
	internal static class LuauStateILUtilities {

		/// <summary>
		/// A type array containing one element of either <see cref="size_t"/> or <see cref="void"/>* depending on if safe IL types are enabled.
		/// </summary>
		private static readonly Type[] LUAU_STATE_CTOR_TYPE_ARRAY = [typeof(PLuaState)];
		private static readonly ConstructorInfo CTOR_ARGUMENT_NULL_EXCEPTION_2 = typeof(ArgumentNullException).GetConstructor([typeof(string), typeof(string)])!;
		private static readonly ConstructorInfo CTOR_LUAU_STATE = typeof(LuauState).GetConstructor(BindingFlags.Instance | BindingFlags.Public, LUAU_STATE_CTOR_TYPE_ARRAY)!;
		private static readonly MethodInfo LUAU_STATE_DISPOSE = typeof(LuauState).GetMethod("DisposeExtern", BindingFlags.Instance | BindingFlags.NonPublic)!;
		private static readonly MethodInfo LUAU_STATE_ENTER_LOCK = typeof(LuauState).GetMethod(nameof(LuauState.EnterLock), BindingFlags.Instance | BindingFlags.Public)!;
		private static readonly MethodInfo LUAU_STATE_EXIT_LOCK = typeof(LuauState).GetMethod(nameof(LuauState.ExitLock), BindingFlags.Instance | BindingFlags.Public)!;
		private static readonly FieldInfo LUAU_STATE_CURRENT = typeof(LuauState).GetField(nameof(LuauState._current), BindingFlags.Static | BindingFlags.NonPublic)!;

		/// <summary>
		/// The same code use by <see cref="MakeLuauStateMethods(TypeBuilder?, MethodBase, ref int, string?)"/> which generates a specially formatted name that allows
		/// lookups from Luau. Increments <paramref name="methodID"/>.
		/// </summary>
		/// <param name="methodID"></param>
		/// <param name="declaringTypeFullName"></param>
		/// <param name="methodName"></param>
		/// <returns></returns>
		internal static string GenerateName(ref int methodID, string declaringTypeFullName, string methodName) {
			string name = $"<LUAU_BRIDGE>_{methodID++:X8}_{declaringTypeFullName}::{methodName}";
			return name;
		}

		/// <summary>
		/// An alternative variant of <see cref="MakeLuauStateMethods(TypeBuilder?, string)"/> which assembles the name of the method for you using standard naming
		/// schemes. The naming scheme in use allows <see cref="LuauState.GetFunctionName(int)"/> to work with these functions while still allowing them
		/// to be uniquely identifiable. Increments <paramref name="methodID"/>.
		/// </summary>
		/// <param name="dynamicType">The <see cref="TypeBuilder"/> if an actual assembly is being built.</param>
		/// <param name="originalCSharp"></param>
		/// <param name="methodID"></param>
		/// <param name="nameOverride"></param>
		/// <returns></returns>
		internal static (DynamicMethod, MethodBuilder?) MakeLuauStateMethods(TypeBuilder? dynamicType, MethodBase originalCSharp, ref int methodID, string? nameOverride = null) {
			return MakeLuauStateMethods(dynamicType, nameOverride ?? GenerateName(
				ref methodID,
				originalCSharp.DeclaringType?.FullName ?? throw new NotSupportedException("Method has no declaring type."),
				originalCSharp.Name
			));
		}

		/// <summary>
		/// A helper method which generates one or both of the methods used for an unmanaged C function in Luau.
		/// This handles all of the arguments and static branching for you.
		/// </summary>
		/// <param name="dynamicType">The <see cref="TypeBuilder"/> if an actual assembly is being built.</param>
		/// <param name="name"></param>
		/// <returns></returns>
		internal static (DynamicMethod, MethodBuilder?) MakeLuauStateMethods(TypeBuilder? dynamicType, string name) {
#if GENERATE_DEBUGGING_ASSEMBLY
			ArgumentNullException.ThrowIfNull(dynamicType);
			MethodBuilder debug = dynamicType!.DefineMethod(
				name,
				MethodAttributes.Static,
				typeof(int),
				LUAU_STATE_CTOR_TYPE_ARRAY
			);
#endif

			DynamicMethod prod = new DynamicMethod(
				name,
				typeof(int),
				LUAU_STATE_CTOR_TYPE_ARRAY,
				true
			);

#if GENERATE_DEBUGGING_ASSEMBLY
			return (prod, debug);
#else
			return (prod, null);
#endif
		}

		/// <summary>
		/// This helper method does all of the work of initializing the <see cref="LuauState"/> from this unmanaged method.
		/// It returns the <see cref="LocalBuilder"/> storing the <see cref="LuauState"/> instance after emitting the IL to load
		/// it from the method argument (or raise an exception if it's null), and then emits an entrance to a try/finally block 
		/// wherein the state is locked and <see cref="LuauState.Current"/> is updated appropriately for the current thread.
		/// <para/>
		/// <strong>You MUST use a <see langword="using"/> statement around this method!</strong> Disposing of the return value
		/// closes the method properly, emits the <c>finally</c> block, and reverts the state.
		/// <para/>
		/// In case the method is given a bad argument and the <see cref="LuauState"/> cannot be created, this also emits the code
		/// that handles raising an appropriate exception as well.
		/// <para/>
		/// If at any point you must prematurely exit, use <see cref="ILGeneratorExtensions.EmitAutoReturn(ILGenerator)"/> to return 
		/// values from the state. This has the same behavior as <see cref="OpCodes.Ret"/>, but handling for the exception block is
		/// done for you (i.e. storing to a result local and using <see cref="OpCodes.Leave"/> when necessary).
		/// </summary>
		/// <param name="il">The <see cref="ILGenerator"/> to emit to.</param>
		/// <param name="stateLocal">The <see cref="LocalBuilder"/> which stores the <see cref="LuauState"/>.</param>
		internal static IDisposable LuauMethod(ILGenerator il, out LocalBuilder stateLocal) {
			stateLocal = il.DeclareNamedLocal(typeof(LuauState), "luauState");

			il.Emit(OpCodes.Ldarg_0);

			Label stateNotNull = il.EmitJump(OpCodes.Brtrue);
			il.Emit(OpCodes.Ldstr, "L");
			il.Emit(OpCodes.Ldstr, "Luau state is null!");
			il.Emit(OpCodes.Newobj, CTOR_ARGUMENT_NULL_EXCEPTION_2);
			il.Emit(OpCodes.Throw);

			il.MarkLabel(stateNotNull);
			il.Emit(OpCodes.Ldarg_0);
			il.Emit(OpCodes.Newobj, CTOR_LUAU_STATE);
			il.Emit(OpCodes.Stloc, stateLocal);

			LocalBuilder oldStaticStateLocal = il.DeclareNamedLocal(typeof(LuauState), "oldStaticCurrentValue");

			il.Emit(OpCodes.Ldloc, stateLocal);
			il.Emit(OpCodes.Call, LUAU_STATE_ENTER_LOCK);

			il.Emit(OpCodes.Ldsfld, LUAU_STATE_CURRENT);
			il.Emit(OpCodes.Stloc, oldStaticStateLocal);
			il.Emit(OpCodes.Ldloc, stateLocal);
			il.Emit(OpCodes.Stsfld, LUAU_STATE_CURRENT);

			// Enter block for the lock:
			il.PushAutoExceptionBlock(typeof(int));
			return new LuauMethodAutoScope {
				Generator = il,
				LuauStateLocal = stateLocal,
				OldStaticCurrentState = oldStaticStateLocal
			};
		}

		private readonly struct LuauMethodAutoScope : IDisposable {
			public required ILGenerator Generator { get; init; }

			public required LocalBuilder LuauStateLocal { get; init; }

			public required LocalBuilder OldStaticCurrentState { get; init; }

			public void Dispose() {
				Generator.BeginFinallyBlock();
				{
					// Unset LuauState._current
					Generator.Emit(OpCodes.Ldloc, OldStaticCurrentState);
					Generator.Emit(OpCodes.Stsfld, LUAU_STATE_CURRENT);

					// Dispose first, it uses the lock, so since we are in it, we keep it.
					Generator.Emit(OpCodes.Ldloc, LuauStateLocal);
					Generator.Emit(OpCodes.Call, LUAU_STATE_DISPOSE);

					// Finally exit the lock.
					Generator.Emit(OpCodes.Ldloc, LuauStateLocal);
					Generator.Emit(OpCodes.Call, LUAU_STATE_EXIT_LOCK);
				}
				Generator.PopAutoExceptionBlockAndLoadReturn();
				Generator.Emit(OpCodes.Ret);
			}
		}

	}
}
