using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using System.Text;

using Luau.API;
using Luau.Native;

namespace Luau.Interop.Wrapper {
	partial class MethodCallAdapter {
		/// <summary>
		/// Methods which assist in the creation of iterators, for the <c>__iter</c> metamethod.
		/// </summary>
		private static unsafe class IteratorHelpers {
			const string THIS_IS_IMPOSSIBLE = "This should be impossible! The fact that this has happened indicates something has gone FATALLY WRONG with the engine itself! Please report this bug immediately, and provide your script!";


			/// <summary>
			/// A reference to the <see cref="LuauState.NewUserdataWithDestructor"/> method.
			/// </summary>
			private static readonly MethodInfo LUAU_STATE_NEW_USERDATA_WITH_DTOR = typeof(LuauState).GetMethod(nameof(LuauState.NewUserdataWithDestructor))!;

			/// <summary>
			/// A reference to the <see cref="LuauState.PushArrayForEnumNames(int)"/> method.
			/// </summary>
			private static readonly MethodInfo LUAU_STATE_PUSH_ARRAY_FOR_ENUM_NAMES = typeof(LuauState).GetMethod(nameof(LuauState.PushArrayForEnumNames))!;

			/// <summary>
			/// A reference to the <see cref="LuauEnumeratorDestructor"/> method.
			/// </summary>
			private static readonly MethodInfo LUAU_ENUMERATOR_DTOR = typeof(IteratorHelpers).GetMethod(nameof(LuauEnumeratorDestructor), BindingFlags.NonPublic | BindingFlags.Static)!;

			/// <summary>
			/// A reference to the <see cref="LuauMoveNextCurrent"/> method.
			/// </summary>
			private static readonly MethodInfo LUAU_MOVE_NEXT_CURRENT = typeof(IteratorHelpers).GetMethod(nameof(LuauMoveNextCurrent), BindingFlags.NonPublic | BindingFlags.Static)!;

			/// <summary>
			/// A reference to the <see cref="LuauMoveNextEnumValue"/> method.
			/// </summary>
			private static readonly MethodInfo LUAU_MOVE_NEXT_ENUM_VALUE = typeof(IteratorHelpers).GetMethod(nameof(LuauMoveNextEnumValue), BindingFlags.NonPublic | BindingFlags.Static)!;

			/// <summary>
			/// A reference to the <see cref="LuauState.PushCFunctionPtr"/> method.
			/// </summary>
			private static readonly MethodInfo LUAU_STATE_PUSH_UNMANAGED_C_FUNCTION = typeof(LuauState).GetMethod(nameof(LuauState.PushCFunctionPtr), BindingFlags.Public | BindingFlags.Instance)!;


			/*	FUTURE XAN: A CRASH COURSE ON ITERATORS
			 	
			 	An Iterator returns three values:
			 		1. Iteration Funcion
			 		2. Private State
			 		3. Initial Public Statte
			 		
			 		1. Iteration Function
			 			THIS FUNCTION ACCEPTS TWO PARAMETERS ONLY: Private State, Public State
			 			
			 			This function returns *n* values. These values are the ones that come after "for", so it can be any amount.
			 			VITALLY: WHILE IT CAN RETURN ANY AMOUNT OF VALUES, THE FIRST ORDINAL IS RESERVED FOR THE PUBLIC STATE.
			 			
			 			When calling the Iteration Function, the value for the public state is set to that first ordinally returned value.
			 			*Traditionally* this is an incrementing integer, but this is not necessary. The important part is:
			 			IF THE FIRST ORDINAL RETURNS NIL, IT TERMINATES THE ITERATOR. Return any other value (even false) and it will continue.
			 			
			 		2. Private State
			 			This value is passed into the Private State argument of the Iteration Function every time it gets called. 
						It can be anything, even nil, and is the same reference every time.
			 			
			 		3. Initial Public State
			 			This is a variable that gets returned by and passed back into the Iteration Function, making it a kind of state as well.
			 			However, this state is exposed to the outside in the form of the first return value that the Iteration Function returns,
			 			so it should not store any private state information. 
						
						Typically it is an integer ordinal (it is in `ipairs`).
			  
			  
				So how do we get C# enumerators into iterators? It's easier than you think.
				Since the interface is so dirt simple, all we have to do is a translation of GetEnumerator()
				We can leave the type opaque to Luau, that is, we can use UserdataHandle set to GCHandle mode and have a handle to the IEnumerator instance,
				without giving it a type tag, since it will never be exposed to the user script.

				We'll use an accumulator integer in the public state. We don't really need it for anything and it seems like the most useful thing to provide
				to the Luau script since even in C# we might sometimes tack an "int index" into a foreach loop.

				The private state will be that userdata representing the IEnumerator. We'll return Current as the second return value from the iteration function.

				Basically:

				function SomeObject:__iter()
					local function MoveNext(state, accumulator)
						-- state is the IEnumerator as userdata.
						if (state:MoveNext()) then -- Would be a C# invocation, not a Lua method call.
							return accumulator + 1, state.Current
						else
							return nil, nil
						end
					end
					return MoveNext, self:GetEnumerator(), 0
				end
			 */

			/// <summary>
			/// Emits the IL that represents the body of the <c>__iter</c> metamethod. For enums, use <see cref="EmitCompleteEnumIterMetamethod"/>, which allows
			/// iterating the static type itself instead of an instance of that type.
			/// <para/>
			/// <strong>Note:</strong> This is a complete metamethod; it wraps in <see cref="CoreFunctions.LuauMethod(ILGenerator, out LocalBuilder)"/>. Do not
			/// use this inside of an existing block!
			/// </summary>
			/// <param name="il">The <see cref="ILGenerator"/> to write to.</param>
			/// <param name="declaringType">The type that declared the <see cref="IEnumerable.GetEnumerator"/> method.</param>
			/// <param name="enumerableType">The specific implemementation of <see cref="IEnumerable"/> or <see cref="IEnumerable{T}"/> that is being translated.</param>
			/// <returns></returns>
			internal static unsafe void EmitCompleteIterMetamethod(ILGenerator il, TypeMetadata declaringType, Type enumerableType) {
				using (CoreFunctions.LuauMethod(il, out LocalBuilder stateLocal)) {
					LocalBuilder selfLocal = il.DeclareLocal(declaringType.ResolvedType);
					TypeHelpers.EmitLuauToCSharpConversion(il, stateLocal, selfLocal, declaringType, null, "self", 1);

					// There is a certain order to this.
					// The first return value is the iterator function.
					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldftn, LUAU_MOVE_NEXT_CURRENT);
					il.Emit(OpCodes.Ldstr, $"{declaringType.ResolvedType.Name}:__iter<MoveNext>");
					il.Emit(OpCodes.Ldc_I4_0);
					il.Emit(OpCodes.Call, LUAU_STATE_PUSH_UNMANAGED_C_FUNCTION);

					///////////////////////////////////////////////////////////////////////////

					// The next return value is the private state. 
					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldc_I4, sizeof(size_t));
					il.Emit(OpCodes.Conv_U);
					il.Emit(OpCodes.Ldftn, LUAU_ENUMERATOR_DTOR);
					il.Emit(OpCodes.Call, LUAU_STATE_NEW_USERDATA_WITH_DTOR);
					// ^ void* on stack, also pushes userdata onto luau stack, that's why this is second.

					il.Emit(OpCodes.Ldloca, selfLocal);
					il.Emit(OpCodes.Constrained, declaringType.ResolvedType);
					il.Emit(OpCodes.Callvirt, enumerableType.GetMethod("GetEnumerator")!);
					il.Emit(OpCodes.Call, GC_HANDLE_ALLOC);
					il.Emit(OpCodes.Call, GC_HANDLE_TO_INTPTR);
					// ^ ssize_t on stack

					il.Emit(OpCodes.Stobj, typeof(ssize_t)); // Store pointer.

					///////////////////////////////////////////////////////////////////////////

					// And lastly, the initial accumulator.
					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldc_I4_0);
					il.Emit(OpCodes.Conv_I8);
					il.Emit(OpCodes.Call, LUAU_STATE_PUSH_INTEGER);

					il.Emit(OpCodes.Ldc_I4_3);
					il.EmitAutoReturn();
				}
			}

			/// <summary>
			/// Emits a special, alternate iterator specifically for enums that allows enumerating the type itself to inspect every value.
			/// Like ipairs, it returns (name, value).
			/// <para/>
			/// <strong>Note:</strong> This is a complete metamethod; it wraps in <see cref="CoreFunctions.LuauMethod(ILGenerator, out LocalBuilder)"/>. Do not
			/// use this inside of an existing block!
			/// </summary>
			/// <param name="il"></param>
			/// <param name="enumType"></param>
			internal static void EmitCompleteEnumIterMetamethod(ILGenerator il, TypeMetadata enumType) {
				using (CoreFunctions.LuauMethod(il, out LocalBuilder stateLocal)) {

					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldc_I4_1); // Stack location
					il.Emit(OpCodes.Ldc_I4, enumType.TypeTag);
					il.Emit(OpCodes.Ldc_I4_0); // Do not allow inheritance. Static bindings must be exact.
					il.Emit(OpCodes.Call, LUAU_STATE_GET_MATCHING_CLASS_VALUE_TYPE);
					il.Emit(OpCodes.Ldc_I4, (int)LuauType.Table); // Only emits table if the type is a match.
					Label isStatic = il.EmitJump(OpCodes.Beq);

					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldstr, $"Cannot iterate over a value from {enumType.ResolvedType}. Instead, iterate the type table {enumType.ResolvedType} itself.");
					il.Emit(OpCodes.Call, ERROR_DEBUG);
					il.EmitAutoReturn();

					il.MarkLabel(isStatic);

					// There is a certain order to this.
					// The first return value is the iterator function.
					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldftn, LUAU_MOVE_NEXT_ENUM_VALUE);
					il.Emit(OpCodes.Ldstr, $"{enumType.ResolvedType.Name}:__iter<MoveNext>");
					il.Emit(OpCodes.Ldc_I4_0);
					il.Emit(OpCodes.Call, LUAU_STATE_PUSH_UNMANAGED_C_FUNCTION);

					///////////////////////////////////////////////////////////////////////////

					// The next return value is the private state.
					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldc_I4, enumType.TypeTag);
					il.Emit(OpCodes.Call, LUAU_STATE_PUSH_ARRAY_FOR_ENUM_NAMES);

					///////////////////////////////////////////////////////////////////////////

					// And lastly, the accumulator.
					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldc_I4_0);
					il.Emit(OpCodes.Conv_I8);
					il.Emit(OpCodes.Call, LUAU_STATE_PUSH_INTEGER);

					il.Emit(OpCodes.Ldc_I4_3);
					il.EmitAutoReturn();
				}
			}

			#region Standard Iterator

			/// <summary>
			/// The unmanaged destructor used for freeing the custom userdata from memory, since this isn't a tagged type.
			/// </summary>
			/// <param name="L"></param>
			/// <param name="userdataMemoryBlock"></param>
			[UnmanagedCallersOnly]
			private static unsafe void LuauEnumeratorDestructor(void* L, void* userdataMemoryBlock) {
				// The memory block is a pointer to a nint value.
				// The nint value at that referenced memory is the one returned by GCHandle.ToIntPtr()

				// It would be the GCHandle directly but I'm pretty sure it's not an unmanaged struct,
				// and it's meant to be opaque anyway, so this would not be future proof.
				ssize_t gcHandleAsCSIntPtr = *(ssize_t*)userdataMemoryBlock;
				GCHandle handle = GCHandle.FromIntPtr(gcHandleAsCSIntPtr);
				if (handle.IsAllocated) {
					handle.Free();
				} else {
					throw new InvalidOperationException($"INTERNAL ERROR: GCHandle is not allocated?! {THIS_IS_IMPOSSIBLE}");
				}
			}

			/// <summary>
			/// The implementation of MoveNext in Luau, returned by the iterator. This is the inner local function, the first of the three
			/// values that <c>__iter</c> returns.
			/// </summary>
			/// <param name="L"></param>
			/// <returns></returns>
			[UnmanagedCallersOnly]
			private static unsafe int LuauMoveNextCurrent(lua_State L) {
				using LuauState state = new LuauState(L);
				try {
					state.EnterLock();
					// FUTURE XAN: HEY!
					// DON'T CONFUSE YOURSELF!
					// Traditionally, you represent C# values as Userdata, using the unmanaged UserdataHandle struct.

					// Here, you break that tradition.

					// You just allocate a nint at the memory in question, instead of a UserdataHandle.
					// The nint you allocate is NOT a pointer. It is the opaque handle value returned by GCHandle.ToIntPtr();

					// NO, YOU CAN'T USE LIGHT USERDATA.
					// Yes, it's wasteful to allocate a whole 8 bytes on the heap for storing a number.
					// But you need the destructor functionality, you need Luau GC to manage the object.
					// LightUserdatas are not managed by Luau GC.

					if (!state.IsUserdata(1)) {
						state.DumpStackValues();
						throw new InvalidOperationException($"INTERNAL ERROR: Enumerator wasn't a userdata?! {THIS_IS_IMPOSSIBLE}");
					}
					if (!state.IsNumberOrInteger(2)) {
						state.DumpStackValues();
						throw new InvalidOperationException($"INTERNAL ERROR: Accumulator wasn't a number?! {THIS_IS_IMPOSSIBLE}");
					}
					if (state.ObjLen(1) != sizeof(ssize_t) + sizeof(delegate* unmanaged<void*, void*, void>)) {
						// n.b. Because we used NewUserdataWithDtor, the destructor has to be tacked onto the end of our allocated memory.
						// See: https://github.com/XansWorkshop/luau/blob/6d36d483cb88973276af611198169f76f3ce05b0/VM/src/lapi.cpp#L1715-L1717
						state.DumpStackValues();
						Godot.GD.Print(state.ObjLen(1));
						throw new InvalidOperationException($"INTERNAL ERROR: State userdata was not the correct size in memory?! {THIS_IS_IMPOSSIBLE}");
					}

					ssize_t gcHandleAsCSIntPtr = *(ssize_t*)state.ToUserdata(1);
					GCHandle gcHandle = GCHandle.FromIntPtr(gcHandleAsCSIntPtr);
					if (!gcHandle.IsAllocated) {
						throw new InvalidOperationException($"INTERNAL ERROR: GCHandle is not allocated?! {THIS_IS_IMPOSSIBLE}");
					}

					IEnumerator? enumerator = (IEnumerator?)gcHandle.Target;
					if (enumerator is null) {
						throw new InvalidOperationException($"INTERNAL ERROR: C# IEnumerator instance is null?! {THIS_IS_IMPOSSIBLE}");
					}

					bool hasNext = enumerator.MoveNext();
					if (hasNext) {
						long accumulator = state.ToInteger(2);
						accumulator++;

						state.PushInteger(accumulator);
						state.PushObject(enumerator.Current, true);
						state.Replace(2);
						state.Replace(1);
						// return accumulator, enumerator
					} else {
						state.PushNil();
						state.Replace(1);
						state.PushNil();
						state.Replace(2);
						// return nil, nil
					}

					return 2;
				} finally {
					state.ExitLock();
				}
			}

			#endregion

			#region Enum Iterator

			/// <summary>
			/// The implementation of MoveNext in Luau, returned by the iterator. This is the inner local function, the first of the three
			/// values that <c>__iter</c> returns.
			/// </summary>
			/// <param name="L"></param>
			/// <returns></returns>
			[UnmanagedCallersOnly]
			private static int LuauMoveNextEnumValue(lua_State L) {
				using LuauState state = new LuauState(L);
				try {
					state.EnterLock();
					// Ironically, in base Luau, you can just have __iter return pairs({some hardcoded table}) for this.
					// But I don't know if that's doable here.
					if (!state.IsTable(1)) {
						state.DumpStackValues();
						throw new InvalidOperationException($"INTERNAL ERROR: Array wasn't a table?! {THIS_IS_IMPOSSIBLE}");
					}
					if (!state.IsNumberOrInteger(2)) {
						state.DumpStackValues();
						throw new InvalidOperationException($"INTERNAL ERROR: Accumulator wasn't an integer?! {THIS_IS_IMPOSSIBLE}");
					}

					long accumulator = state.ToInteger(2);

					// Stack 1 is the names/values bound array. {{name, name, name}, {value, value, value}}
					// To figure out how many more we have, we need to get the length of the names array.
					// Or the values array. Doesn't matter, they are the same.
					state.RawGetI(1, 1);
					bool hasNext = accumulator < state.ObjLen(-1);
					state.Pop();

					if (hasNext) {
						accumulator++;

						state.RawGetI(1, 1);
						state.RawGetI(-1, (int)accumulator);
						state.Replace(2);
						state.Pop(); // Pop because we still have RawGetI(1, 1) on top and need it off.

						state.RawGetI(1, 2); // 3
						state.RawGetI(-1, (int)accumulator); // 4
						state.Replace(3); // 3
						// No pop, because we REPLACED RawGetI(1, 2) with ^

						state.PushInteger(accumulator);
						state.Replace(1); // Put accumulator into 1
						
						// Trim the stack
						state.SetTop(3);

						// return accumulator, enum name, enum value
					} else {
						state.SetTop(0);
						state.PushNil();
						state.PushNil();
						state.PushNil();
						// return nil, nil, nil
					}

					return 3;
				} finally {
					state.ExitLock();
				}
			}

			#endregion
		}
	}
}
