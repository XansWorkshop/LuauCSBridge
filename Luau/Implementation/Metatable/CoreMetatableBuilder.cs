using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.Metrics;
using System.Linq;
using System.Linq.Expressions;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

using Luau.API;
using Luau.API.Access;
using Luau.API.Delegates;
using Luau.API.Types;
using Luau.Implementation.Wrapper;
using Luau.Implementation.Wrapper.TypeManagement;
using Luau.Native;

namespace Luau.Implementation.Metatable {

	/// <summary>
	/// This class controls the creation of the "core" metatables, which are the universal metatables applied to all (light)userdata
	/// instances managed by this system.
	/// </summary>
	internal static unsafe class CoreMetatableBuilder {

		/// <summary>
		/// Creates the metatable used for <see cref="LuauTypeStorage.USERDATA_TAG_CSHARP_INSTANCE"/> and <see cref="LuauTypeStorage.USERDATA_TAG_CSHARP_TYPE_DECLARATION"/> itself.
		/// <para/>
		/// The metatable is pushed onto the provided <paramref name="state"/>'s stack.
		/// </summary>
		/// <param name="state"></param>
		internal static void MakeMasterMetatable(LuauState state) {
			state.NewTable();
			int metatable = state.GetTop();

			state.NewTable();
			state.Dup(); // Dup so __newindex shares the cache too. This optimizes some memory usage.
			state.PushCFunctionPtr(&IndexMetamethod, "__index", 1);
			state.SetField(metatable, "__index");

			// state.NewTable();
			state.PushCFunctionPtr(&NewIndexMetamethod, "__newindex", 1);
			state.SetField(metatable, "__newindex");

			state.NewTable();
			state.PushCFunctionPtr(&CallMetamethod, "__call", 1);
			state.SetField(metatable, "__call");

			state.PushInteger((long)Operator.Equals);
			state.PushCFunctionPtr(&UniversalOperatorMetamethod, "__lt", 1);
			state.SetField(metatable, "__eq");

			state.PushInteger((long)Operator.LessThan);
			state.PushCFunctionPtr(&UniversalOperatorMetamethod, "__lt", 1);
			state.SetField(metatable, "__lt");

			state.PushInteger((long)Operator.LessEqual);
			state.PushCFunctionPtr(&UniversalOperatorMetamethod, "__le", 1);
			state.SetField(metatable, "__le");

			state.PushInteger((long)Operator.Add);
			state.PushCFunctionPtr(&UniversalOperatorMetamethod, "__add", 1);
			state.SetField(metatable, "__add");

			state.PushInteger((long)Operator.Subtract);
			state.PushCFunctionPtr(&UniversalOperatorMetamethod, "__sub", 1);
			state.SetField(metatable, "__sub");

			state.PushInteger((long)Operator.Multiply);
			state.PushCFunctionPtr(&UniversalOperatorMetamethod, "__mul", 1);
			state.SetField(metatable, "__mul");

			state.PushInteger((long)Operator.Divide);
			state.PushCFunctionPtr(&UniversalOperatorMetamethod, "__div", 1);
			state.SetField(metatable, "__div");

			state.PushInteger((long)Operator.UnaryMinus);
			state.PushCFunctionPtr(&UniversalOperatorMetamethod, "__unm", 1);
			state.SetField(metatable, "__unm");

			state.PushInteger((long)Operator.Modulus);
			state.PushCFunctionPtr(&UniversalOperatorMetamethod, "__mod", 1);
			state.SetField(metatable, "__mod");

			state.PushCFunctionPtr(&ConcatMetamethod, "__concat", 0);
			state.SetField(metatable, "__concat");

			state.PushCFunctionPtr(&PowMetamethod, "__pow", 0);
			state.SetField(metatable, "__pow");

			state.PushCFunctionPtr(&ToStringMetamethod, "__tostring", 0);
			state.SetField(metatable, "__tostring");

			state.PushCFunctionPtr(&IteratorMetamethod, "__iter", 0);
			state.SetField(metatable, "__iter");

			// Hide and protect the metatable.
			state.PushBoolean(false);
			state.SetField(metatable, "__metatable");

			// Part of my fork of Luau. This basically makes __metatable properly invisible (like, it returns nil, not false as set above).
			// Setting the metatable will also show a different error.
			// In base Luau this does nothing so it's safe to keep here.
			state.PushBoolean(true);
			state.RawSetField(metatable, "__xan_metatable_hidden");

			state.SetTableReadOnly(metatable, true);
			// Metatable is on the stack here.
		}

		/// <summary>
		/// Used in <c>__index</c> to try to get built in methods. Returns -1 if no member is found.
		/// </summary>
		/// <param name="state"></param>
		/// <param name="name"></param>
		/// <returns></returns>
		private static int TryIndexingBuiltInMethod(LuauState state, string name) {
			Enum? boxedEnum = null;
			switch (name) {
				case nameof(CastTo):
					state.PushCFunctionPtr(&CastTo, "CastTo", 0);
					return 1;
				case nameof(TryCastTo):
					state.PushCFunctionPtr(&TryCastTo, "TryCastTo", 0);
					return 1;
				case nameof(IsA):
					state.PushCFunctionPtr(&IsA, "IsA", 0);
					return 1;
				case nameof(GetType):
					state.PushCFunctionPtr(&GetType, "GetType", 0);
					return 1;
				case nameof(IsEnum):
					state.PushCFunctionPtr(&IsEnum, "IsEnum", 0);
					return 1;
				case nameof(IsEnumerable):
					state.PushCFunctionPtr(&IsEnumerable, "IsEnumerable", 0);
					return 1;
				case nameof(ToTable):
					state.PushCFunctionPtr(&ToTable, "ToTable", 0);
					return 1;
				case nameof(MakeGenericType):
					state.PushCFunctionPtr(&MakeGenericType, "MakeGenericType", 0);
					return 1;


				case nameof(Combine):
					// For Enums: These method names are kind of general and locking them out of ALL types just
					// because Enum wants the name is not fair nor practical. So, we soft-fail if it's not an enum.
					state.TryToObject(1, out boxedEnum);
					if (boxedEnum == null) break;

					state.PushCFunctionPtr(&Combine, "Combine", 0);
					return 1;
				case nameof(Remove):
					state.TryToObject(1, out boxedEnum);
					if (boxedEnum == null) break;

					state.PushCFunctionPtr(&Remove, "Remove", 0);
					return 1;
				case nameof(Mask):
					state.TryToObject(1, out boxedEnum);
					if (boxedEnum == null) break;

					state.PushCFunctionPtr(&Mask, "Mask", 0);
					return 1;
				case nameof(HasAnyOf):
					state.TryToObject(1, out boxedEnum);
					if (boxedEnum == null) break;

					state.PushCFunctionPtr(&HasAnyOf, "HasAnyOf", 0);
					return 1;
				case nameof(HasAllOf):
					state.TryToObject(1, out boxedEnum);
					if (boxedEnum == null) break;

					state.PushCFunctionPtr(&HasAllOf, "HasAllOf", 0);
					return 1;
				case nameof(HasNoneOf):
					state.TryToObject(1, out boxedEnum);
					if (boxedEnum == null) break;

					state.PushCFunctionPtr(&HasNoneOf, "HasNoneOf", 0);
					return 1;
				case "Name":
					state.TryToObject(1, out boxedEnum);
					if (boxedEnum == null) {
						// Maybe it's a type.
						if (state.TryToObject(1, out Type? type).HasValue && type != null) {
							state.Pop(); // Free up space.
							state.PushString(type.Name);
							return 1;
						}
						break;
					}

					state.Pop(); // Free up space.
					state.PushString(Enum.GetName(boxedEnum.GetType(), boxedEnum));
					return 1;
				case "Value":
					state.TryToObject(1, out boxedEnum);
					if (boxedEnum == null) break;

					state.Pop(); // Free up space.
					state.PushInteger(unchecked((long)EnumIntConverter.EnumAsUInt64(boxedEnum)));
					return 1;
			}

			// If we don't handle it, maybe someone else will.
			foreach (MemberAccessMarshal marshal in LuauState.MemberAccessMarshals) {
				int retSize = marshal.OnGettingUniversalMembers(state, name);
				if (retSize >= 0) return retSize;
			}
			return -1;
		}

		#region Core Metamethods

		/// <summary>
		/// Uses one upvalue for a value of <see cref="Operator"/>
		/// </summary>
		/// <param name="L"></param>
		/// <returns></returns>
		[UnmanagedCallersOnly]
		private static int UniversalOperatorMetamethod(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {

				Type? type = state.TypeOfUserdata(1);
				if (type == null) return state.Error($"Unexpected value for parameter 'self' (object expected, got {state.RichTypeNameOf(1)})");

				if (!LuauState.MemberAccessMarshals.Any(marshal => marshal.IsTypeAllowed(type))) {
					return state.Error($"Type '{type}' is restricted. New instances cannot be created, and no properties nor functions are accessible.");
				}

				Operator @operator = (Operator)state.ToIntegerExplicit(LuauState.UpvalueIndex(1));
				Func<LuauState, int> function = OperatorExposer.GetOperatorFrom(state, @operator);

				// Frees stack space before pushing result so this always works.
				return function(state);
			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static int ConcatMetamethod(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				Type? type = state.TypeOfUserdata(1);
				if (type == null) return state.Error($"Unexpected value for parameter 'self' (object expected, got {state.RichTypeNameOf(1)})");

				if (!LuauState.MemberAccessMarshals.Any(marshal => marshal.IsTypeAllowed(type))) {
					return state.Error($"Type '{type}' is restricted. New instances cannot be created, and no properties nor functions are accessible.");
				}

				object? concat = default;
				state.ToObjectOrLuauError("this", 1, ref concat);
				state.TryToObject(2, out object? whatever);
				if (concat is IConcatMetamethod concatImpl) {
					state.Pop(); // Free stack space
					state.Push(concatImpl.Concat(whatever));
					return 1;
				} else {
					return state.Error($"Concatenation is not supported; ({(concat?.GetType()?.Name ?? "nil")} .. {state.RichTypeNameOf(2)}) is not implemented.");
				}
			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static int PowMetamethod(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				Type? type = state.TypeOfUserdata(1);
				if (type == null) return state.Error($"Unexpected value for parameter 'self' (object expected, got {state.RichTypeNameOf(1)})");

				if (!LuauState.MemberAccessMarshals.Any(marshal => marshal.IsTypeAllowed(type))) {
					return state.Error($"Type '{type}' is restricted. New instances cannot be created, and no properties nor functions are accessible.");
				}

				object? pow = default;
				state.ToObjectOrLuauError("this", 1, ref pow);
				state.TryToObject(2, out object? whatever);
				if (pow is IPowMetamethod powImpl) {
					state.Pop(); // Free stack space
					state.Push(powImpl.Pow(whatever));
					return 1;
				} else {
					return state.Error($"Exponentiation is not supported; ({(pow?.GetType()?.Name ?? "nil")} ^ {state.RichTypeNameOf(2)}) is not implemented.");
				}
			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static int ToStringMetamethod(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				object? self = null;
				state.ToObjectOrLuauError("self", 1, ref self);
				state.Pop(); // Free stack space
				if (self is Enum enumValue) {
					state.PushString(LuauState.EnumToStringShared(enumValue));
				} else {
					state.PushString(self?.ToString() ?? "null");
				}
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		/// <summary>
		/// Pushes the iterator and its states onto the stack, if the type is <see cref="IEnumerable"/>. Raises an error otherwise.
		/// </summary>
		/// <param name="L"></param>
		/// <returns></returns>
		[UnmanagedCallersOnly]
		private static int IteratorMetamethod(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				Type? type = state.TypeOfUserdata(1);
				if (type == null) return state.Error($"Unexpected value for parameter 'self' (object expected, got {state.RichTypeNameOf(1)})");

				object? value = null;
				state.ToObjectOrLuauError("self", 1, ref value);
				if (value == null) throw new InvalidOperationException("This exception should be unreachable.");

				if (!LuauState.MemberAccessMarshals.Any(marshal => marshal.IsTypeAllowed(type))) {
					return state.Error($"Type '{type}' is restricted. New instances cannot be created, and no properties nor functions are accessible.");
				}

				int tag = state.GetUserdataTag(1);
				if (!state.CheckStack(3)) return state.Error("Stack overflow! Cannot push all elements of an interator.");

				if (tag == LuauTypeStorage.USERDATA_TAG_CSHARP_TYPE_DECLARATION) {
					if (type.IsEnum) {
						return LuauIterator.PushIteratorOverEnumMembers(state, type);
					} else {
						return state.Error("Cannot iterate over a type unless it is an Enum.");
					}
				}
				if (value is IEnumerable enumerable) {
					return LuauIterator.PushIteratorToLuauStack(state, enumerable);
				} else if (value is IEnumerator enumerator) {
					return LuauIterator.PushIteratorToLuauStack(state, enumerator);
				}
				return state.Error("This type is not enumerable; you cannot iterate over it in a for loop.");
			} finally {
				state.ExitLock();
			}
		}

#endregion

		#region Indexers and Constructors

		private static string MakeStaticAccessError(string kind, string member, bool isInstanceAccessingStaticMember) {
			string start = $"{kind} '{member}' is";
			if (isInstanceAccessingStaticMember) {
				return $"{start} static. You must access it from the type declaration itself, not on an instance of this type.";
			} else {
				return $"{start} an instance member. You must access it on an instance of this type, not on the type declaration itself.";
			}
		}

		[UnmanagedCallersOnly]
		private static int CallMetamethod(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				if (!state.CheckStack(2)) {
					// Only need to push the function itself, and possibly a duplicate on the first load.
					return state.Error("Stack overflow! Insufficient space to prepare function call.");
				}
				Type? type = state.TypeOfUserdata(1);
				if (type == null) return state.Error("This __call metamethod can only be used on an instance of a C# type, or a type table.");
				bool targetIsType = state.GetUserdataTag(1) == LuauTypeStorage.USERDATA_TAG_CSHARP_TYPE_DECLARATION;
				if (!targetIsType) return state.Error("To construct a new instance, call its actual type declaration like a function, not this instance.");

				if (type.IsEnum) {
					//return state.Error("Enums cannot be constructed. Instead, access the individual members as properties.");
					if (!state.IsInteger(1)) {
						return state.Error($"Invalid type for parameter 'value' (expected integer, got {state.RichTypeNameOf(1)}).");
					}
					long valueRaw = state.ToIntegerExplicit(1);
					state.Pop(); // Free stack space
					state.Push(Enum.ToObject(type, valueRaw));
					return 1;
				} else {
					if (!LuauState.MemberAccessMarshals.Any(marshal => marshal.IsTypeAllowed(type))) {
						return state.Error($"Type '{type.Name}' is restricted. New instances cannot be created, and no properties nor functions are accessible.");
					}
				}
								
				// Try reading from cache. We store the cache in an upvalue.
				void* cacheIndex = (void*)type.TypeHandle.Value;
				LuauType thisTypeStorageType = state.RawGetP(LuauState.UpvalueIndex(1), cacheIndex); // Reads this type in the upvalue, which is a table

				if (thisTypeStorageType == LuauType.Function) {
					// If a function is cached, that's the constructor.
					// Overwrite the first slot so it's at the bottom, in the correct place for a call.
					state.Replace(1);
					// And the number of arguments is whatever is provided.
					LuauStatus status = state.PCall(state.GetTop() - 1, LuauState.LUA_MULTRET);
					if (status != LuauStatus.OK) {
						string msg = state.ToStringImplicit(-1)!;
						state.Pop();
						return state.Error(msg);
					}
					return state.GetTop(); // Then whatever is on the stack is the return value.

				} else if (thisTypeStorageType is LuauType.Integer) {
					// Cached failure type.
					RejectionReason cachedRejectionReason = (RejectionReason)state.ToIntegerExplicit(-1);
					return state.Error(cachedRejectionReason.MakeErrorMessage(type.Name, string.Empty, false));
				}

				// At this point, nothing is cached.
				ImmutableArray<MemberAccessMarshal> allowance = LuauState.MemberAccessMarshals;
				RejectionReason lastRejectionReason = RejectionReason.NotCreatable;
				for (int i = 0; i < allowance.Length; i++) {
					MemberAccessMarshal marshal = allowance[i];
					MethodBase? ctor = marshal.OnTypeConstructed(type, out lastRejectionReason);
					if (ctor == null) {
						if (lastRejectionReason.IsFinal) {
							break;
						} else {
							continue;
						}
					}

					// At this point, the Luau stack is the type, followed by all constructor arguments.
					// This can be used to our advantage:
					// Push the constructor to the top...
					state.PushCSMethod(ctor);

					state.Dup(); // Also make a duplicate, to store it:
					state.RawSetP(LuauState.UpvalueIndex(1), cacheIndex);

					// Then overwrite the first slot so it's at the bottom, in the correct place for a call.
					state.Replace(1);
					// And the number of arguments is whatever is provided.
					LuauStatus status = state.PCall(state.GetTop() - 1, LuauState.LUA_MULTRET);
					if (status != LuauStatus.OK) {
						string msg = state.ToStringImplicit(-1)!;
						state.Pop();
						return state.Error(msg);
					}
					return state.GetTop(); // Whatever is on the stack is the return value.
				}

				state.PushNumber((long)lastRejectionReason);
				state.RawSetP(LuauState.UpvalueIndex(1), cacheIndex);
				return state.Error(lastRejectionReason.MakeErrorMessage(type.Name, string.Empty, false));

			} finally {
				state.ExitLock();
			}
		}

		const int INDEXER_CACHE_TYPE_LITERAL = 0;
		const int INDEXER_CACHE_TYPE_PROPERTY = 1;
		const int INDEXER_CACHE_TYPE_INSTANCE_EVENT = 2;
		const int INDEXER_CACHE_TYPE_FIELD = 3;
		const int INDEXER_CACHE_TYPE_CLOSURE = 4;

		[UnmanagedCallersOnly]
		private static int IndexMetamethod(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {

				Type? type = state.TypeOfUserdata(1);
				if (type == null) return state.Error("This __index metamethod can only be used on an instance of a C# type, or a type table.");
				bool targetIsType = state.GetUserdataTag(1) == LuauTypeStorage.USERDATA_TAG_CSHARP_TYPE_DECLARATION;

				if (!LuauState.MemberAccessMarshals.Any(marshal => marshal.IsTypeAllowed(type))) {
					return state.Error($"Type '{type.Name}' is restricted. New instances cannot be created, and no properties nor functions are accessible.");
				}

				// Special case:
				LuauType typeOfKey = state.TypeOf(2);
				if (typeOfKey == LuauType.Number || typeOfKey == LuauType.Integer) {
					if (type.IsEnum) {
						// Special case.
						return state.Error(RejectionReasonHelpers.MakeErrorMessage(RejectionReason.NoSuchMember, type.Name, "[indexer]", false));
					}

					double value = state.ToNumberImplicit(2);
					long intValue = state.ToIntegerImplicit(2);
					if (value == intValue) {
						ImmutableArray<MemberAccessMarshal> intAllowance = LuauState.MemberAccessMarshals;
						RejectionReason intLastRejectionReason = RejectionReason.NoSuchMember;
						for (int i = 0; i < intAllowance.Length; i++) {
							PropertyInfo? getter = intAllowance[i].OnIntegerGet(type, out Type? indexType, out intLastRejectionReason);
							if (getter != null)  {
								if (getter.GetMethod != null) {
									if (!state.CheckStack(1)) return state.Error("Stack overflow! Insufficient space to prepare indexer.");

									object? instance = null;
									if (!getter.GetMethod.IsStatic) state.TryToObject(1, type, out instance);
									state.TryToObject(2, indexType!, out object? boxedIndex);
									boxedIndex = DecrementBoxedIntegerOrIOR(boxedIndex!);
									state.Push(getter.GetValue(instance, [boxedIndex]));
									return 1;
								} else {
									return state.Error(RejectionReasonHelpers.MakeErrorMessage(RejectionReason.ReadOrWriteOnly, type.Name, "[indexer]", true));
								}
							}
						}
						return state.Error(RejectionReasonHelpers.MakeErrorMessage(RejectionReason.NoSuchMember, type.Name, "[indexer]", true));
					} else {
						return state.Error($"Invalid value for parameter 'memberName' (as a number, it should be a whole number with no decimals).");
					}
				} else if (typeOfKey != LuauType.String) {
					return state.Error($"Invalid type for parameter 'memberName' (expected (string | number | integer), got {state.RichTypeNameOf(2)}).");
				}
				string key = state.ToStringExplicit(2, false)!;

				// Special:
				int builtIn = TryIndexingBuiltInMethod(state, key);
				if (builtIn >= 0) return builtIn;

				// Now that any methods are out of the way, we can index members.
				if (type.IsEnum) {
					// Special case.
					if (!state.CheckStack(1)) return state.Error("Stack overflow! Insufficient space to prepare indexer.");
					if (!Enum.TryParse(type, key, out object? value)) {
						return state.Error(RejectionReasonHelpers.MakeErrorMessage(RejectionReason.NoSuchMember, type.Name, key, true));
					}
					state.Push((Enum)value);
					return 1;
				}

				if (!state.CheckStack(6)) return state.Error("Stack overflow! Insufficient space to prepare indexer.");
				// 6 is the greatest size.

				// TODO:
				// Should __index also access Item (the indexer in C#)?

				#region Index Cache

				// Try reading from cache. We store the cache in an upvalue.
				void* cacheIndex = (void*)type.TypeHandle.Value;
				LuauType thisTypeStorageType = state.RawGetP(LuauState.UpvalueIndex(1), cacheIndex); // Reads this type in the upvalue, which is a table
				int cachedResultStorage = state.GetTop();

				if (thisTypeStorageType == LuauType.Nil) {
					// We have no storage for this type yet. Make a storage table.
					state.Pop();
					state.NewTable(0, 16);
					state.Dup();
					state.RawSetP(LuauState.UpvalueIndex(1), cacheIndex);
				} else {
					// But if we do have storage, try reading what is stored.
					LuauType readCacheType = state.RawGetField(-1, key);
					if (readCacheType == LuauType.Table) {
						// A table is used to store a cached result, due to ambiguity.
						int table = state.GetTop();

						// [1] stores its kind
						state.RawGetI(table, 1);
						long kind = state.ToIntegerExplicit(-1);
						state.Pop();
						if (kind == INDEXER_CACHE_TYPE_LITERAL) {
							// Literal value or method literal. [2] stores the value.
							state.RawGetI(table, 2);
							return 1;

						} else if (kind == INDEXER_CACHE_TYPE_PROPERTY) {
							// Property.
							// [2] stores a GCHandle IntPtr to a LuauCFunction
							// [3] stores if it's static (used by properties and fields)
							// [4] stores the name of the original method
							state.RawGetI(table, 2);
							GCHandle luauCFunction = GCHandle.FromIntPtr(state.ToLightUserdataSafe(-1));
							state.Pop();
							if (!luauCFunction.IsAllocated || luauCFunction.Target is not LuauCFunction function) return state.Error("Invalid GCHandle to LuauCFunction?");

							state.RawGetI(table, 4);
							string methodName = state.ToStringExplicit(-1)!;

							// Push function with type closure variable:
							state.Push(type);
							state.PushCFunction(function, methodName, 1);

							// Read isStatic:
							state.RawGetI(table, 3);
							bool isStatic = state.ToBooleanExplicit(-1);
							state.Pop();

							if (targetIsType != isStatic) return state.Error(MakeStaticAccessError("Property", key, isStatic));

							if (!isStatic) state.PushValue(1); // Push this
							state.Call(isStatic ? 0 : 1, 1); // Call function with 1 return value
							return 1;

						} else if (kind == INDEXER_CACHE_TYPE_INSTANCE_EVENT) {
							// Instance Event.
							// [2] stores the EventInfo as a GCHandle light userdata
							// Push stack[1] as an object and use it as the second argument in EventHandle
							// n.b. static events are stored as kind=1 because they share the same EventHandle reference.
							state.RawGetI(table, 2);
							GCHandle eventInfo = GCHandle.FromIntPtr(state.ToLightUserdataSafe(-1));
							state.Pop();
							if (!eventInfo.IsAllocated || eventInfo.Target is not EventInfo @event) return state.Error("Invalid GCHandle to EventInfo?");

							state.TryToObject(1, out object? instance);
							state.Push(new EventHandle(@event, instance));
							return 1;

						} else if (kind == INDEXER_CACHE_TYPE_FIELD) {
							// Instance Field.
							// [2] stores the FieldInfo as a GCHandle light userdata
							// Push stack[1] as an object and use it as the instance argument of FieldInfo.GetValue
							// n.b. static readonly/const fields are stored as kind=1 because they share the same value.
							state.RawGetI(table, 2);
							GCHandle eventInfo = GCHandle.FromIntPtr(state.ToLightUserdataSafe(-1));
							state.Pop();
							if (!eventInfo.IsAllocated || eventInfo.Target is not FieldInfo field) return state.Error("Invalid GCHandle to FieldInfo?");

							state.RawGetI(table, 3);
							bool isStatic = state.ToBooleanExplicit(-1);
							state.Pop();

							object? instance = null;
							if (!isStatic) state.TryToObject(1, out instance);
							field.GetValue(instance);
							return 1;

						} else if (kind == INDEXER_CACHE_TYPE_CLOSURE) {
							// Closure.
							// [2] stores a GCHandle IntPtr to a LuauCFunction
							// [3] stores if it's static (used by properties and fields)
							// [4] stores the name of the original method
							state.RawGetI(table, 2);
							GCHandle luauCFunction = GCHandle.FromIntPtr(state.ToLightUserdataSafe(-1));
							state.Pop();
							if (!luauCFunction.IsAllocated || luauCFunction.Target is not LuauCFunction function) return state.Error("Invalid GCHandle to LuauCFunction?");

							state.RawGetI(table, 4);
							string methodName = state.ToStringExplicit(-1)!;

							state.Push(type);
							state.PushCFunction(function, methodName, 1);
							return 1;

						} else {
							return state.Error("Unrecognized cache value kind");
						}

					} else if (readCacheType is LuauType.Integer) {
						// A number indicates a cached rejection reason.
						RejectionReason cachedRejectionReason = (RejectionReason)state.ToIntegerExplicit(-1);
						return state.Error(cachedRejectionReason.MakeErrorMessage(type.Name, key, true));

					} else if (readCacheType is not LuauType.Nil and not LuauType.None) {
						// Any other non-nil type indicates a cached literal.
						return 1;

					}
				}

				#endregion

				#region Index Resolution

				// At this point, nothing is cached.
				ImmutableArray<MemberAccessMarshal> allowance = LuauState.MemberAccessMarshals;
				RejectionReason lastRejectionReason = RejectionReason.NoSuchMember;
				for (int i = 0; i < allowance.Length; i++) {
					MemberAccessMarshal marshal = allowance[i];
					if (!marshal.IsTypeAllowed(type)) continue;
					MemberInfo? mbr = marshal.OnMemberGet(type, key, out lastRejectionReason);
					if (mbr == null) {
						if (lastRejectionReason.IsFinal) {
							break;
						} else {
							continue;
						}
					}


					bool isProperty = false;
					if (mbr is PropertyInfo property) {
						if (property.GetMethod == null) {
							lastRejectionReason = RejectionReason.ReadOrWriteOnly;
							break;
						}

						// Kind of a hack with the if statements.
						mbr = property.GetMethod;
						isProperty = true;
					}
					if (mbr is MethodInfo method) {
						LuauCFunction adapter = MethodAdapter.MakeAdapter(method);
						state.Push(type);
						state.PushCFunction(adapter, method.Name, 1);
						state.NewArray(4); // 3 for the closure push method

						// Push 0 if it's a method, 1 if it's a property, for the type integer.
						state.PushInteger(isProperty ? INDEXER_CACHE_TYPE_PROPERTY : INDEXER_CACHE_TYPE_CLOSURE);
						state.RawSetI(-2, 1);

						// Push adapter method as a GCHandle
						GCHandle adapterHandle = GCHandle.Alloc(adapter);
						state.PushLightUserdata((void*)GCHandle.ToIntPtr(adapterHandle));
						state.RawSetI(-2, 2);

						// Unused if this is a method instead of a property.
						bool isStatic = method.IsStatic;
						state.PushBoolean(isStatic);
						state.RawSetI(-2, 3);

						// Push adapter method name
						state.PushString(method.Name);
						state.RawSetI(-2, 4);

						// Cache the method reference table:
						state.RawSetField(cachedResultStorage, key);

						// Now only the function is on the stack.
						if (isProperty) {
							if (targetIsType != isStatic) return state.Error(MakeStaticAccessError("Property", key, isStatic));

							if (!isStatic) state.PushValue(1); // Push this
							state.Call(isStatic ? 0 : 1, 1); // Call function with 1 return value
						}
						// n.b. if it's a method (shouldCall = false), static access is fine even on instance methods.
						// We might be getting a reference to the function itself.

						return 1;

					} else if (mbr is FieldInfo field) {
						if (targetIsType) {
							if (field.IsStatic) {
								state.Push(field.GetValue(null), false);
								// Wait: Possible optimization.
								if (field.IsLiteral || field.IsInitOnly) {
									// The field is either const or readonly. We can cache its value.
									state.NewArray(2);
									state.PushInteger(INDEXER_CACHE_TYPE_LITERAL);
									state.RawSetI(-2, 1); // [1] = 0 meaning literal value is stored

									state.PushValue(-2); // Load field constant
									state.RawSetI(-2, 2); // [2] stores the value.

									// Store cache.
									state.RawSetField(cachedResultStorage, key);
								} else {

									// For an instance field, we have a slightly different cache technique.
									// The value itself will differ per instance, but the underlying FieldInfo will not.
									// We can cache the FieldInfo as a result.
									state.NewArray(2);
									state.PushInteger(INDEXER_CACHE_TYPE_FIELD);
									state.RawSetI(-2, 1); // [1] = 3 meaning FieldInfo

									// Push the EventInfo as a light userdata to a GCHandle:
									state.PushLightUserdata((void*)GCHandle.ToIntPtr(GCHandle.Alloc(field)));
									state.RawSetI(-2, 2); // [2] stores the value.

									state.PushBoolean(true);
									state.RawSetI(-2, 3); // [3] stores if it's static.

								}
							} else {
								return state.Error(MakeStaticAccessError("Field", key, false));
							}
						} else {
							if (field.IsStatic) {
								return state.Error(MakeStaticAccessError("Field", key, true));
							} else {
								state.TryToObject(1, out object? instance, false);
								state.Push(field.GetValue(instance));

								// For an instance field, we have a slightly different cache technique.
								// The value itself will differ per instance, but the underlying FieldInfo will not.
								// We can cache the FieldInfo as a result.
								state.NewArray(2);
								state.PushInteger(INDEXER_CACHE_TYPE_FIELD);
								state.RawSetI(-2, 1); // [1] = 3 meaning FieldInfo

								// Push the EventInfo as a light userdata to a GCHandle:
								state.PushLightUserdata((void*)GCHandle.ToIntPtr(GCHandle.Alloc(field)));
								state.RawSetI(-2, 2); // [2] stores the value.

								state.PushBoolean(false);
								state.RawSetI(-2, 3); // [3] stores if it's static.

								// Store cache.
								state.RawSetField(cachedResultStorage, key);
							}
						}
						return 1;

					} else if (mbr is EventInfo @event) {
						if (targetIsType) {
							if (@event.AddMethod!.IsStatic) {
								state.Push(new EventHandle(@event, null));

								// An event is always the same event for a given type, so we cache it as a literal.
								state.NewArray(2);
								state.PushInteger(INDEXER_CACHE_TYPE_LITERAL);
								state.RawSetI(-2, 1); // [1] = 0 meaning literal value is stored

								state.PushValue(-2); // Load field constant
								state.RawSetI(-2, 2); // [2] stores the value.

								// Store cache.
								state.RawSetField(cachedResultStorage, key);

								return 1;
							} else {
								return state.Error(MakeStaticAccessError("Event", key, false));
							}
						} else {
							if (@event.AddMethod!.IsStatic) {
								return state.Error(MakeStaticAccessError("Event", key, true));
							} else {
								// For an instance event, we have a slightly different cache technique.
								// The EventHandle itself will differ per instance, but the underlying EventInfo will not.
								// We can cache the EventInfo as a result.
								state.NewArray(2);
								state.PushInteger(INDEXER_CACHE_TYPE_INSTANCE_EVENT);
								state.RawSetI(-2, 1); // [1] = 2 meaning EventInfo
								
								// Push the EventInfo as a light userdata to a GCHandle:
								state.PushLightUserdata((void*)GCHandle.ToIntPtr(GCHandle.Alloc(@event)));
								state.RawSetI(-2, 2); // [2] stores the value.

								// Store cache.
								state.RawSetField(cachedResultStorage, key);

								// Anyway, now we instantiate the EventHandle.
								state.TryToObject(1, out object? instance);
								state.Push(new EventHandle(@event, instance));
								return 1;
							}
						}

					} else {
						return state.Error($"Internal error: '{key}' from {type.FullName} was associated with unsupported member type {mbr.GetType().Name}. This is not your mistake; please contact whoever made the program you are writing a script for.");
					}
				}

				#endregion

				state.PushNumber((long)lastRejectionReason);
				state.RawSetField(cachedResultStorage, key);
				return state.Error(lastRejectionReason.MakeErrorMessage(type.Name, key, true));
			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static int NewIndexMetamethod(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {

				Type? type = state.TypeOfUserdata(1);
				if (type == null) return state.Error("This __newindex metamethod can only be used on an instance of a C# type, or a type table.");
				bool targetIsType = state.GetUserdataTag(1) == LuauTypeStorage.USERDATA_TAG_CSHARP_TYPE_DECLARATION;

				if (!LuauState.MemberAccessMarshals.Any(marshal => marshal.IsTypeAllowed(type))) {
					return state.Error($"Type '{type.Name}' is restricted. New instances cannot be created, and no properties nor functions are accessible.");
				}

				// Special case:
				LuauType typeOfKey = state.TypeOf(2);
				if (typeOfKey == LuauType.Number || typeOfKey == LuauType.Integer) {
					if (type.IsEnum) {
						// Special case.
						return state.Error(RejectionReasonHelpers.MakeErrorMessage(RejectionReason.NoSuchMember, type.Name, "[indexer]", false));
					}

					double value = state.ToNumberImplicit(2);
					long intValue = state.ToIntegerImplicit(2);

					// n.b. number is implicit and integer is explicit intentionally.
					// The former skips an IsNumber() call.
					// The latter skips an IsNumber()/IsString() call to convert/parse.
					if (value == intValue) {
						ImmutableArray<MemberAccessMarshal> intAllowance = LuauState.MemberAccessMarshals;
						RejectionReason intLastRejectionReason = RejectionReason.NoSuchMember;
						for (int i = 0; i < intAllowance.Length; i++) {
							PropertyInfo? setter = intAllowance[i].OnIntegerSet(type, out Type? indexType, out intLastRejectionReason);
							if (setter != null) {
								if (setter.SetMethod != null) {
									if (!state.CheckStack(1)) return state.Error("Stack overflow! Insufficient space to prepare newindexer.");

									object? instance = null;
									if (!setter.SetMethod.IsStatic) state.TryToObject(1, type, out instance);
									state.TryToObject(2, indexType!, out object? boxedIndex);
									state.TryToObject(3, setter.PropertyType, out object? boxedValue);
									boxedIndex = DecrementBoxedIntegerOrIOR(boxedIndex!);
									setter.SetValue(instance, boxedValue, [boxedIndex]);

									return 0;
								} else {
									return state.Error(RejectionReasonHelpers.MakeErrorMessage(RejectionReason.ReadOrWriteOnly, type.Name, "[indexer]", false));
								}
							}
						}
						return state.Error(RejectionReasonHelpers.MakeErrorMessage(RejectionReason.NoSuchMember, type.Name, "[indexer]", false));
					} else {
						return state.Error($"Invalid value for parameter 'memberName' (as a number, it should be a whole number with no decimals).");
					}
				} else if (typeOfKey != LuauType.String) {
					return state.Error($"Invalid type for parameter 'memberName' (expected (string | number | integer), got {state.RichTypeNameOf(2)}).");
				}
				string key = state.ToStringExplicit(2, false)!;
				if (type.IsEnum) {
					// Special case.
					return state.Error(RejectionReasonHelpers.MakeErrorMessage(RejectionReason.ReadOrWriteOnly, type.Name, key, false));
				}

				if (!state.CheckStack(6)) return state.Error("Stack overflow! Insufficient space to prepare newindexer.");

				// [3] is the value.

				#region NewIndex Cache

				// Try reading from cache. We store the cache in an upvalue.
				void* cacheIndex = (void*)type.TypeHandle.Value;
				LuauType thisTypeStorageType = state.RawGetP(LuauState.UpvalueIndex(1), cacheIndex); // Reads this type in the upvalue, which is a table
				int cachedResultStorage = state.GetTop();

				if (thisTypeStorageType == LuauType.Nil) {
					// We have no storage for this type yet. Make a storage table.
					state.Pop();
					state.NewTable(0, 16);
					state.Dup();
					state.RawSetP(LuauState.UpvalueIndex(1), cacheIndex);
				} else {
					// But if we do have storage, try reading what is stored.
					LuauType readCacheType = state.RawGetField(-1, key);
					if (readCacheType == LuauType.Table) {
						// A table is used to store a cached result, due to ambiguity.
						int table = state.GetTop();

						// [1] stores its kind
						state.RawGetI(table, 1);
						long kind = state.ToIntegerExplicit(-1);
						state.Pop();
						if (kind == INDEXER_CACHE_TYPE_LITERAL) {
							// Literal value. [2] stores the value.
							// This means that someone tried to set a const / static readonly field. Or tried to set a method.
							return state.Error(RejectionReasonHelpers.MakeErrorMessage(RejectionReason.ReadOrWriteOnly, type.Name, key, false));

						} else if (kind == INDEXER_CACHE_TYPE_PROPERTY) {
							// Property.
							// [2] stores a GCHandle IntPtr to a LuauCFunction
							// [3] stores if it's static (used by properties and fields)
							// [4] stores the name of the original method
							state.RawGetI(table, 2);
							GCHandle luauCFunction = GCHandle.FromIntPtr(state.ToLightUserdataSafe(-1));
							state.Pop();
							if (!luauCFunction.IsAllocated || luauCFunction.Target is not LuauCFunction function) return state.Error("Invalid GCHandle to LuauCFunction?");

							state.RawGetI(table, 4);
							string methodName = state.ToStringExplicit(-1)!;

							// Push function with upvalue:
							state.Push(type);
							state.PushCFunction(function, methodName, 1);

							// Read isStatic:
							state.RawGetI(table, 3);
							bool isStatic = state.ToBooleanExplicit(-1);
							state.Pop();

							if (targetIsType != isStatic) return state.Error(MakeStaticAccessError("Property", key, isStatic));

							if (!isStatic) state.PushValue(1); // Push this
							state.PushValue(3); // Push value
							state.Call(isStatic ? 1 : 2, 0); // Call function
							return 0;

						} else if (kind == INDEXER_CACHE_TYPE_INSTANCE_EVENT) {
							return state.Error(RejectionReasonHelpers.MakeErrorMessage(RejectionReason.MemberNotVariable, type.Name, key, false));

						} else if (kind == INDEXER_CACHE_TYPE_FIELD) {
							// Instance Field.
							// [2] stores the FieldInfo as a GCHandle light userdata
							// [3] stores if it is static.
							// Push stack[1] as an object and use it as the instance argument of FieldInfo.GetValue
							// n.b. static readonly/const fields are stored as kind=1 because they share the same value.
							state.RawGetI(table, 2);
							GCHandle eventInfo = GCHandle.FromIntPtr(state.ToLightUserdataSafe(-1));
							state.Pop();
							if (!eventInfo.IsAllocated || eventInfo.Target is not FieldInfo field) return state.Error("Invalid GCHandle to FieldInfo?");
							if (field.IsInitOnly || field.IsLiteral) return state.Error(RejectionReasonHelpers.MakeErrorMessage(RejectionReason.ReadOrWriteOnly, type.Name, key, false));

							state.RawGetI(table, 3);
							bool isStatic = state.ToBooleanExplicit(-1);
							state.Pop();

							object? instance = null;
							if (!isStatic) state.TryToObject(1, out instance);
							state.TryToObject(3, field.FieldType, out object? value);
							field.SetValue(instance, value);
							return 0;

						} else if (kind == INDEXER_CACHE_TYPE_CLOSURE) {
							return state.Error(RejectionReasonHelpers.MakeErrorMessage(RejectionReason.MemberNotVariable, type.Name, key, false));

						} else {
							return state.Error("Unrecognized cache value kind");
						}

					} else if (readCacheType is LuauType.Integer) {
						// A number indicates a cached rejection reason.
						RejectionReason cachedRejectionReason = (RejectionReason)state.ToIntegerExplicit(-1);
						return state.Error(cachedRejectionReason.MakeErrorMessage(type.Name, key, true));

					} else if (readCacheType is not LuauType.Nil and not LuauType.None) {
						// Any other non-nil type indicates a cached literal.
						return 1;

					}
				}

				#endregion

				#region NewIndex Resolution

				// At this point, nothing is cached.
				ImmutableArray<MemberAccessMarshal> allowance = LuauState.MemberAccessMarshals;
				RejectionReason lastRejectionReason = RejectionReason.NoSuchMember;
				for (int i = 0; i < allowance.Length; i++) {
					MemberAccessMarshal marshal = allowance[i];
					if (!marshal.IsTypeAllowed(type)) continue;
					MemberInfo? mbr = marshal.OnMemberSet(type, key, out lastRejectionReason);
					if (mbr == null) {
						if (lastRejectionReason.IsFinal) {
							break;
						} else {
							continue;
						}
					}


					bool isProperty = false;
					if (mbr is PropertyInfo property) {
						if (property.SetMethod == null) {
							lastRejectionReason = RejectionReason.ReadOrWriteOnly;
							break;
						}

						isProperty = true;
						mbr = property.SetMethod;
					}
					if (mbr is MethodInfo method) {
						LuauCFunction adapter = MethodAdapter.MakeAdapter(method);
						state.Push(type); // Store type that we resolved this method from.
						state.PushCFunction(adapter, method.Name, 1);
						state.NewArray(4);

						// Push 4 if it's a method, 1 if it's a property, for the type integer.
						state.PushInteger(isProperty ? INDEXER_CACHE_TYPE_PROPERTY : INDEXER_CACHE_TYPE_CLOSURE);
						state.RawSetI(-2, 1);

						// Push a GCHandle to the adapter method.
						GCHandle adapterHandle = GCHandle.Alloc(adapter);
						state.PushLightUserdata((void*)GCHandle.ToIntPtr(adapterHandle));
						state.RawSetI(-2, 2);

						// Push isStatic
						bool isStatic = method.IsStatic;
						state.PushBoolean(isStatic);
						state.RawSetI(-2, 3);

						// Push method name as well.
						state.PushString(method.Name);
						state.RawSetI(-2, 4);

						// Cache the method reference table:
						state.RawSetField(cachedResultStorage, key);

						// Now only the function is on the stack.
						if (isProperty) {
							// Set the property here now.
							if (targetIsType != isStatic) return state.Error(MakeStaticAccessError("Property", key, isStatic));

							if (!isStatic) state.PushValue(1); // Push this
							state.PushValue(3); // Push value
							state.Call(isStatic ? 1 : 2, 0);
							return 0;
						} else {
							// Fail, because we can't set a method. We still cached it though.
							state.Pop();

							return state.Error(RejectionReasonHelpers.MakeErrorMessage(RejectionReason.MemberNotVariable, type.Name, key, false));
						}

					} else if (mbr is FieldInfo field) {
						if (targetIsType) {
							if (field.IsStatic) {

								// For an instance field, we have a slightly different cache technique.
								// The value itself will differ per instance, but the underlying FieldInfo will not.
								// We can cache the FieldInfo as a result.
								state.NewArray(2);
								state.PushInteger(INDEXER_CACHE_TYPE_FIELD);
								state.RawSetI(-2, 1); // [1] = 3 meaning FieldInfo

								// Push the EventInfo as a light userdata to a GCHandle:
								state.PushLightUserdata((void*)GCHandle.ToIntPtr(GCHandle.Alloc(field)));
								state.RawSetI(-2, 2); // [2] stores the value.

								state.PushBoolean(true);
								state.RawSetI(-2, 3); // [3] stores if it's static.

								if (field.IsLiteral || field.IsInitOnly) return state.Error(RejectionReasonHelpers.MakeErrorMessage(RejectionReason.ReadOrWriteOnly, type.Name, key, false));
								state.TryToObject(3, field.FieldType, out object? result);
								field.SetValue(null, result);
							} else {
								return state.Error(MakeStaticAccessError("Field", key, false));
							}
						} else {
							if (field.IsStatic) {
								return state.Error(MakeStaticAccessError("Field", key, true));
							} else {

								// For an instance field, we have a slightly different cache technique.
								// The value itself will differ per instance, but the underlying FieldInfo will not.
								// We can cache the FieldInfo as a result.
								state.NewArray(2);
								state.PushInteger(INDEXER_CACHE_TYPE_FIELD);
								state.RawSetI(-2, 1); // [1] = 3 meaning FieldInfo

								// Push the EventInfo as a light userdata to a GCHandle:
								state.PushLightUserdata((void*)GCHandle.ToIntPtr(GCHandle.Alloc(field)));
								state.RawSetI(-2, 2); // [2] stores the value.

								state.PushBoolean(false);
								state.RawSetI(-2, 3); // [3] stores if it's static.

								if (field.IsInitOnly) return state.Error(RejectionReasonHelpers.MakeErrorMessage(RejectionReason.ReadOrWriteOnly, type.Name, key, false));
								state.TryToObject(1, out object? instance);
								state.TryToObject(3, field.FieldType, out object? result);
								field.SetValue(instance, result);
							}
						}
						return 0;

					} else if (mbr is EventInfo @event) {
						if (targetIsType) {
							if (@event.AddMethod!.IsStatic) {
								state.Push(new EventHandle(@event, null));

								// An event is always the same event for a given type, so we cache it as a literal.
								state.NewArray(2);
								state.PushInteger(INDEXER_CACHE_TYPE_LITERAL);
								state.RawSetI(-2, 1); // [1] = 0 meaning literal value is stored

								state.PushValue(-2); // Load field constant
								state.RawSetI(-2, 2); // [2] stores the value.

								// Store cache.
								state.RawSetField(cachedResultStorage, key);

								// Get rid of the event for __newindex; we can't set it, we just wanted to cache it ahead of time to be useful.
								state.Pop();

								return state.Error(RejectionReasonHelpers.MakeErrorMessage(RejectionReason.MemberNotVariable, type.Name, key, false));
							} else {
								return state.Error(MakeStaticAccessError("Event", key, false));
							}
						} else {
							if (@event.AddMethod!.IsStatic) {
								return state.Error(MakeStaticAccessError("Event", key, true));
							} else {
								// For an instance event, we have a slightly different cache technique.
								// The EventHandle itself will differ per instance, but the underlying EventInfo will not.
								// We can cache the EventInfo as a result.
								state.NewArray(2);
								state.PushInteger(INDEXER_CACHE_TYPE_INSTANCE_EVENT);
								state.RawSetI(-2, 1); // [1] = 2 meaning EventInfo

								// Push the EventInfo as a light userdata to a GCHandle:
								state.PushLightUserdata((void*)GCHandle.ToIntPtr(GCHandle.Alloc(@event)));
								state.RawSetI(-2, 2); // [2] stores the value.

								// Store cache.
								state.RawSetField(cachedResultStorage, key);

								// No need to return the event. Just fail. We can't set an event, we just wanted to cache it ahead of time to be useful.
								return state.Error(RejectionReasonHelpers.MakeErrorMessage(RejectionReason.MemberNotVariable, type.Name, key, false));
							}
						}
					} else {
						return state.Error($"Internal error: '{key}' from {type.FullName} was associated with unsupported member type {mbr.GetType().Name}. This is not your mistake; please contact whoever made the program you are writing a script for.");
					}
				}

				#endregion

				state.PushNumber((long)lastRejectionReason);
				state.RawSetField(cachedResultStorage, key);
				return state.Error(lastRejectionReason.MakeErrorMessage(type.Name, key, false));
			} finally {
				state.ExitLock();
			}
		}

		#endregion

		#region Default Implementations

		[UnmanagedCallersOnly]
		private static int TryCastTo(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				int tagFrom = state.GetUserdataTag(1);
				int tagTo = state.GetUserdataTag(2);

				bool @checked = false;
				if (state.IsBoolean(3)) @checked = state.ToBooleanExplicit(3);
				Operator op = @checked ? Operator.CheckedCast : Operator.UncheckedCast;
				// ^ Optional parameter.

				if (tagFrom != LuauTypeStorage.USERDATA_TAG_CSHARP_INSTANCE) {
					return state.Error($"{nameof(TryCastTo)} must be called on an instance of something.");
				}
				if (tagTo != LuauTypeStorage.USERDATA_TAG_CSHARP_TYPE_DECLARATION) {
					return state.Error($"Unexpected type for parameter 'to' (expected type, got {state.RichTypeNameOf(2)}).");
				}

				state.TryToObject(1, out object? from);
				state.TryToObject(2, out Type? to);
				state.Pop(2); // Free up space
				if (from is null && !to!.IsValueType) {
					state.PushBoolean(true);
					state.PushNil();
					return 2;
				} else if (from is not null && from.GetType().IsAssignableTo(to!)) {
					state.PushBoolean(true);
					state.Push(from);
					return 2;
				}

				Func<LuauState, int> callback = OperatorExposer.GetCastOperatorFrom(state, op, false);
				return callback(state);
			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static int CastTo(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				int tagFrom = state.GetUserdataTag(1);
				int tagTo = state.GetUserdataTag(2);
				bool @checked = false;
				if (state.IsBoolean(3)) @checked = state.ToBooleanExplicit(3);
				Operator op = @checked ? Operator.CheckedCast : Operator.UncheckedCast;
				// ^ Optional parameter.

				if (tagFrom != LuauTypeStorage.USERDATA_TAG_CSHARP_INSTANCE) {
					return state.Error($"{nameof(CastTo)} must be called on an instance of something.");
				}
				if (tagTo != LuauTypeStorage.USERDATA_TAG_CSHARP_TYPE_DECLARATION) {
					return state.Error($"Unexpected type for parameter 'to' (expected type, got {state.RichTypeNameOf(2)}).");
				}

				state.TryToObject(1, out object? from);
				state.TryToObject(2, out Type? to);
				state.Pop(2); // Free up space
				if (from is null && !to!.IsValueType) {
					state.PushNil();
					return 1;
				} else if (from is not null && from.GetType().IsAssignableTo(to!)) {
					state.Push(from);
					return 1;
				}

				Func<LuauState, int> callback = OperatorExposer.GetCastOperatorFrom(state, op, true);
				return callback(state);
			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static int GetType(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				Type? userdataType = state.TypeOfUserdata(1);
				if (userdataType == null || state.GetUserdataTag(1) == LuauTypeStorage.USERDATA_TAG_CSHARP_TYPE_DECLARATION) return state.Error($"{nameof(GetType)}() must be called on an instance.");
				state.Pop(); // Free up space
				state.Push(userdataType);
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static int IsA(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				// In this case, we don't actually care about static vs. instance.
				// Type:IsA(OtherType) is valid.
				Type? userdataType = state.TypeOfUserdata(1);
				Type? argumentType = state.TypeOfUserdata(2);
				if (userdataType == null) return state.Error($"{nameof(IsA)}() must be called on an instance, or on a type declaration.");
				if (argumentType == null || state.GetUserdataTag(2) != LuauTypeStorage.USERDATA_TAG_CSHARP_TYPE_DECLARATION) return state.Error($"The argument passed to {nameof(IsA)}() must be a type declaration.");

				state.Pop(); // Free up space
				state.PushBoolean(userdataType.IsAssignableTo(argumentType));
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static int IsEnum(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				Type? userdataType = state.TypeOfUserdata(1);
				if (userdataType == null) return state.Error($"{nameof(IsEnum)}() must be called on an instance, or on a type declaration.");

				state.Pop(); // Free up space
				state.PushBoolean(userdataType.IsEnum);
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static int IsEnumerable(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				Type? userdataType = state.TypeOfUserdata(1);
				if (userdataType == null) return state.Error($"{nameof(IsEnumerable)}() must be called on an instance, or on a type declaration.");

				state.Pop(); // Free up space
				state.PushBoolean(userdataType.IsAssignableTo(typeof(IEnumerable)));
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static int ToTable(PLuaState L) {
			[UnmanagedCallersOnly]
			static int _ClosureGetLen(PLuaState L) {
				using LuauState state = new LuauState(L);
				state.EnterLock();
				try {
					state.PushValue(LuauState.UpvalueIndex(1));
					return 1;
				} finally {
					state.ExitLock();
				}
			}

			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				if (!state.CheckStack(5)) return state.Error("Stack overflow! Unable to prep table closure.");

				Type? userdataType = state.TypeOfUserdata(1);
				if (userdataType == null || !userdataType.IsAssignableTo(typeof(IEnumerable))) return state.Error($"{nameof(ToTable)}() must be called on an enumerable object type (see IsEnumerable).");
				state.TryToObject(1, out object? result);
				if (result is not Array) {
					//((IEnumerable)result)
					List<object?> intermediary = [];
					foreach (object? obj in (IEnumerable)result!) {
						intermediary.Add(obj);
					}
					result = intermediary.ToArray();
				}

				Array resultArray = (Array)result!;
				state.PushArray(resultArray, true);

				// Make a metatable to store __len
				state.NewTable(0, 1);
				state.PushNumber(resultArray.Length);
				state.PushCFunctionPtr(&_ClosureGetLen, "__len", 1);
				state.RawSetField(-2, "__len");
				state.SetTableReadOnly(-1, true); // Metatable readonly
				state.SetMetatable(-2);
				
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static int MakeGenericType(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				Type? userdataType = state.TypeOfUserdata(1);
				bool targetIsType = state.GetUserdataTag(1) == LuauTypeStorage.USERDATA_TAG_CSHARP_TYPE_DECLARATION;
				if (userdataType == null || !targetIsType) return state.Error($"{nameof(MakeGenericType)}() must be called on a generic C# type, either its definition or an existing constructed type.");
				
				if (!userdataType!.IsGenericType) return state.Error($"The provided type '{userdataType.Name}' is not a generic type.");
				userdataType = userdataType.GetGenericTypeDefinition();

				int argCount = state.GetTop() - 1;
				int desiredArgs = userdataType.GetGenericArguments().Length;
				if (desiredArgs != argCount) return state.Error($"The provided type '{userdataType.Name}' expects {desiredArgs} {(desiredArgs == 1 ? "argument" : "arguments")}, but {argCount} {(argCount == 1 ? "was" : "were")} provided. Note that if this is a nested type, the types of the outer generic type(s) must also be supplied.");

				Type?[] typeArguments = new Type[argCount];
				for (int i = 0; i < argCount; i++) {
					int luauStackIndex = i + 2; // Not +1, +1 is the type itself
					if (!state.TryToObject(luauStackIndex, out typeArguments[i]).HasValue) {
						string? name = state.ToStringExplicit(luauStackIndex);
						typeArguments[i] = GetBuiltInType(name);
					}
					if (typeArguments[i] == null) {
						const string TYPES = @"""boolean"" | ""sbyte"" | ""byte"" | ""short"" | ""ushort"" | ""int"" | ""uint"" | ""long"" | ""integer"" | ""ulong"" | ""ssize_t"" | ""nint"" | ""size_t"" | ""nuint"" | ""float"" | ""double"" | ""number"" | ""string"" | ""vector"" | ""table"" | ""function"" | ""delegate"" | ""userdata"" | ""object"" | ""buffer"" | ""thread"" | ""coroutine""";
						return state.Error($"Unexpected type for parameter 'types...[{luauStackIndex}]' (expected (Type | {TYPES}), got {state.RichTypeNameOf(luauStackIndex)}).");
					}
				}

				state.Pop(); // Free up space
				state.Push(userdataType.MakeGenericType(typeArguments!));
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		private static Type? GetBuiltInType(string? name) {
			return name switch {
				"boolean" => typeof(bool),
				"sbyte" => typeof(sbyte),
				"byte" => typeof(byte),
				"short" => typeof(short),
				"ushort" => typeof(ushort),
				"int" => typeof(int),
				"uint" => typeof(uint),
				"long" or "integer" => typeof(long),
				"ulong" => typeof(ulong),
				"ssize_t" or "nint" => typeof(ssize_t),
				"size_t" or "nuint" => typeof(size_t),
				"float" => typeof(float),
				"double" or "number" => typeof(double),
				"string" => typeof(string),
				"vector" => typeof(Vector4),
				"table" => typeof(StrongTableReference),
				"function" => typeof(StrongFunctionReference),
				"delegate" => typeof(Delegate),
				"userdata" => typeof(StrongUserdataReference),
				"object" => typeof(object),
				"buffer" => typeof(byte[]),
				"thread" or "coroutine" => typeof(LuauState),
				_ => null
			};
		}

		private static object DecrementBoxedIntegerOrIOR(object boxedInt) {
			checked {
				if (boxedInt is sbyte i8) {
					//if (i8 == sbyte.MinValue) throw new IndexOutOfRangeException();
					return i8 - 1;
				} else if (boxedInt is byte u8) {
					//if (u8 == byte.MinValue) throw new IndexOutOfRangeException();
					return u8 - 1;
				} else if (boxedInt is short s16) {
					//if (s16 == short.MinValue) throw new IndexOutOfRangeException();
					return s16 - 1;
				} else if (boxedInt is ushort u16) {
					//if (u16 == ushort.MinValue) throw new IndexOutOfRangeException();
					return u16 - 1;
				} else if (boxedInt is int s32) {
					//if (s32 == int.MinValue) throw new IndexOutOfRangeException();
					return s32 - 1;
				} else if (boxedInt is uint u32) {
					//if (u32 == uint.MinValue) throw new IndexOutOfRangeException();
					return u32 - 1;
				} else if (boxedInt is long s64) {
					//if (s64 == long.MinValue) throw new IndexOutOfRangeException();
					return s64 - 1;
				} else if (boxedInt is ulong u64) {
					//if (u64 == ulong.MinValue) throw new IndexOutOfRangeException();
					return u64 - 1;
				} else {
					throw new NotSupportedException("The numeric type provided is not supported for use in indices.");
				}
			}
		}

		#region ...For Enums

		private static (Type enumType, ulong[] valuesAsUInt64) CommonEnumFilter(LuauState state, bool mustBeFlags, [CallerMemberName] string methodName = "<? metadata failure in C# ?>") {
			Type? desiredEnumType = null;

			int top = state.GetTop();
			if (top == 0) throw state.EError($"Unexpected type for parameter 'self' (expected any Enum, got no value).");

			ulong[] valuesAsUInt64 = new ulong[top];
			for (int i = 1; i <= top; i++) {
				state.TryToObject(i, out Enum? boxedEnum);
				if (i == 1) {
					if (boxedEnum == null) throw state.EError($"Unexpected type for parameter 'self' (expected any Enum, got {state.RichTypeNameOf(i)}).");
					if (mustBeFlags && boxedEnum.GetType().GetCustomAttribute<FlagsAttribute>() == null) throw state.EError($"Enum type '{boxedEnum.GetType().Name}' is not implemented as flags; The '{methodName}' function cannot be used.");
					desiredEnumType = boxedEnum.GetType();
				} else {
					if (boxedEnum == null || boxedEnum.GetType() != desiredEnumType) throw state.EError($"Unexpected type for parameter 'values...[{i - 1}]' (expected {desiredEnumType!.Name}, got {state.RichTypeNameOf(i)}).");
				}
				valuesAsUInt64[i - 1] = EnumIntConverter.EnumAsUInt64(boxedEnum);
			}
			return (desiredEnumType!, valuesAsUInt64);
		}

		[UnmanagedCallersOnly]
		private static int Combine(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				(Type desiredEnumType, ulong[] valuesAsUInt64) = CommonEnumFilter(state, true);
				ulong testValue = valuesAsUInt64[0];
				for (int i = 1; i < valuesAsUInt64.Length; i++) {
					testValue |= valuesAsUInt64[i];
				}
				state.Pop(); // Free up space.
				state.Push(Enum.ToObject(desiredEnumType, testValue));
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static int Remove(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				(Type desiredEnumType, ulong[] valuesAsUInt64) = CommonEnumFilter(state, true);
				ulong testValue = valuesAsUInt64[0];
				ulong joinedOtherValues = 0;
				for (int i = 1; i < valuesAsUInt64.Length; i++) {
					joinedOtherValues |= valuesAsUInt64[i];
				}
				testValue &= ~joinedOtherValues;
				state.Pop(); // Free up space.
				state.Push(Enum.ToObject(desiredEnumType, testValue));
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static int Mask(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				(Type desiredEnumType, ulong[] valuesAsUInt64) = CommonEnumFilter(state, true);
				ulong testValue = valuesAsUInt64[0];
				ulong joinedOtherValues = 0;
				for (int i = 1; i < valuesAsUInt64.Length; i++) {
					joinedOtherValues |= valuesAsUInt64[i];
				}
				testValue &= joinedOtherValues;
				state.Pop(); // Free up space.
				state.Push(Enum.ToObject(desiredEnumType, testValue));
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static int HasAnyOf(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				(Type desiredEnumType, ulong[] valuesAsUInt64) = CommonEnumFilter(state, true);
				ulong testValue = valuesAsUInt64[0];
				ulong joinedOtherValues = 0;
				for (int i = 1; i < valuesAsUInt64.Length; i++) {
					joinedOtherValues |= valuesAsUInt64[i];
				}
				state.Pop(); // Free up space.
				state.PushBoolean((testValue & joinedOtherValues) != 0);
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static int HasAllOf(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				(Type desiredEnumType, ulong[] valuesAsUInt64) = CommonEnumFilter(state, true);
				ulong testValue = valuesAsUInt64[0];
				ulong joinedOtherValues = 0;
				for (int i = 1; i < valuesAsUInt64.Length; i++) {
					joinedOtherValues |= valuesAsUInt64[i];
				}
				state.Pop(); // Free up space.
				state.PushBoolean((testValue & joinedOtherValues) == joinedOtherValues);
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static int HasNoneOf(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				(Type desiredEnumType, ulong[] valuesAsUInt64) = CommonEnumFilter(state, true);
				ulong testValue = valuesAsUInt64[0];
				ulong joinedOtherValues = 0;
				for (int i = 1; i < valuesAsUInt64.Length; i++) {
					joinedOtherValues |= valuesAsUInt64[i];
				}
				state.Pop(); // Free up space.
				state.PushBoolean((testValue & joinedOtherValues) == 0);
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		#endregion

		#endregion

	}
}
