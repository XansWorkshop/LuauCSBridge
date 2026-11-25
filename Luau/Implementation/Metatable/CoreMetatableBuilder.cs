using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

using Godot;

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
			state.PushCFunctionPtr(&IndexMetamethod, "__index", 1);
			state.SetField(metatable, "__index");

			state.NewTable();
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

			/*
			// Part of my fork of Luau. Used to make __type call out to an injected shim method that returns a string.
			// In base Luau this does nothing so it's safe to keep here.
			state.PushBoolean(true);
			state.RawSetField(metatable, "__type");

			NativeBindings.xan_setTypeMetamethodShim(&TypeNameShim);
			*/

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
					if (boxedEnum == null) break;

					state.PushString(Enum.GetName(boxedEnum.GetType(), boxedEnum));
					return 1;
				case "Value":
					state.TryToObject(1, out boxedEnum);
					if (boxedEnum == null) break;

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
				Operator @operator = (Operator)state.ToIntegerExplicit(LuauState.UpvalueIndex(1));
				Func<LuauState, int> function = OperatorExposer.GetOperatorFrom(state, @operator);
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
				object? concat = default;
				state.ToObjectOrLuauError("this", 1, ref concat);
				state.TryToObject(2, out object? whatever);
				if (concat is IConcatMetamethod concatImpl) {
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
				object? pow = default;
				state.ToObjectOrLuauError("this", 1, ref pow);
				state.TryToObject(2, out object? whatever);
				if (pow is IPowMetamethod powImpl) {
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
				if (tag == LuauTypeStorage.USERDATA_TAG_CSHARP_TYPE_DECLARATION) {
					if (type.IsEnum) {
						return LuauIterator.PushIteratorOverEnumMembers(state, type);
					} else {
						return state.Error("Cannot iterate over a type unless it is an Enum.");
					}
				}
				if (value is IEnumerable enumerable) {
#if ENABLE_LIMITING_ITERATORS
					bool canIterate = false;
					Type type = value.GetType();
					foreach (MemberAccessMarshal marshal in LuauState.MemberAccessMarshals) {
						if (marshal.OnCheckingIteratorCompatibility(type)) {
							canIterate = true;
							break;
						}
					}
					if (canIterate) {
						return LuauIterator.PushIteratorToLuauStack(state, enumerable);
					}
#else
					return LuauIterator.PushIteratorToLuauStack(state, enumerable);
#endif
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
					return state.Error("Stack overflow!");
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
					state.Push(Enum.ToObject(type, state.ToIntegerImplicit(1)));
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
					LuauStatus status = state.PCall(state.GetTop() - 1, 1);
					if (status != LuauStatus.OK) {
						string msg = state.ToStringImplicit(-1)!;
						state.Pop();
						return state.Error(msg);
					}
					return 1;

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
					state.PushCSFunction(ctor);

					state.Dup(); // Also make a duplicate, to store it:
					state.RawSetP(LuauState.UpvalueIndex(1), cacheIndex);

					// Then overwrite the first slot so it's at the bottom, in the correct place for a call.
					state.Replace(1);
					// And the number of arguments is whatever is provided.
					LuauStatus status = state.PCall(state.GetTop() - 1, 1);
					if (status != LuauStatus.OK) {
						string msg = state.ToStringImplicit(-1)!;
						state.Pop();
						return state.Error(msg);
					}
					return 1;
				}

				state.PushNumber((long)lastRejectionReason);
				state.RawSetP(LuauState.UpvalueIndex(1), cacheIndex);
				return state.Error(lastRejectionReason.MakeErrorMessage(type.Name, string.Empty, false));

			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static int IndexMetamethod(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {

				Type? type = state.TypeOfUserdata(1);
				if (type == null) return state.Error("This __index metamethod can only be used on an instance of a C# type, or a type table.");
				bool targetIsType = state.GetUserdataTag(1) == LuauTypeStorage.USERDATA_TAG_CSHARP_TYPE_DECLARATION;

				state.AssertIsString("memberName", 2, false);
				string key = state.ToStringExplicit(2, false)!;

				if (!LuauState.MemberAccessMarshals.Any(marshal => marshal.IsTypeAllowed(type))) {
					return state.Error($"Type '{type.Name}' is restricted. New instances cannot be created, and no properties nor functions are accessible.");
				}

				// Special:
				int builtIn = TryIndexingBuiltInMethod(state, key);
				if (builtIn >= 0) return builtIn;

				// Now that any methods are out of the way, we can index members.
				if (type.IsEnum) {
					// Special case.
					if (!state.CheckStack(1)) return state.Error("Stack overflow!");
					if (!Enum.TryParse(type, key, out object? value)) {
						return state.Error(RejectionReasonHelpers.MakeErrorMessage(RejectionReason.NoSuchMember, type.Name, key, true));
					}
					state.Push((Enum)value);
					return 1;
				}

				if (!state.CheckStack(6)) return state.Error("Stack overflow!");
				// 6 is the greatest size.

				// TODO:
				// Should __index also access Item (the indexer in C#)?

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
						// A table is used to store a function, either a property or a method.
						//
						// It contains three values, the first of which indicates if the stored function
						// should be called (true on properties, false on methods), the second of which
						// is true if the method is static, and the third of which is the function itself.
						state.RawGetI(-1, 1);
						bool shouldCall = state.ToBooleanExplicit(-1);
						state.Pop();

						state.RawGetI(-1, 2);
						bool isStatic = state.ToBooleanExplicit(-1);
						state.Pop();

						state.RawGetI(-1, 3); // Push function
						if (shouldCall) {
							if (targetIsType != isStatic) return state.Error(MakeStaticAccessError("Property", key, isStatic));
							
							if (!isStatic) state.PushValue(1); // Push this
							state.Call(isStatic ? 0 : 1, 1); // Call function with 1 return value
						}
						// n.b. if it's a method (shouldCall = false), static access is fine even on instance methods.
						// We might be getting a reference to the function itself.

						return 1; // Return it.

					} else if (readCacheType is LuauType.Integer) {
						// A number indicates a cached rejection reason.
						RejectionReason cachedRejectionReason = (RejectionReason)state.ToIntegerExplicit(-1);
						return state.Error(cachedRejectionReason.MakeErrorMessage(type.Name, key, true));

					} else if (readCacheType is not LuauType.Nil and not LuauType.None) {
						// Any other non-nil type indicates a cached literal.
						return 1;

					}
				}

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
						state.PushCFunction(MethodAdapter.MakeAdapter(method), method.Name, 0);
						state.NewArray(3);

						state.PushBoolean(isProperty);
						state.RawSetI(-2, 1);

						bool isStatic = method.IsStatic;
						state.PushBoolean(isStatic);
						state.RawSetI(-2, 2);

						state.PushValue(-2); // Value under the array is the function
						state.RawSetI(-2, 3);

						state.RawSetField(cachedResultStorage, key);
						// Cache the method reference table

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
								// FIXME: We store failure codes as integers.
								/*
								if (field.IsLiteral || field.IsInitOnly) {
									// The field is either const or readonly. We can cache its value.
									state.Dup();
									state.RawSetField(cachedResultStorage, key);
								}
								*/
							} else {
								return state.Error(MakeStaticAccessError("Field", key, false));
							}
						} else {
							if (field.IsStatic) {
								return state.Error(MakeStaticAccessError("Field", key, true));
							} else {
								state.TryToObject(1, out object? instance, false);
								state.Push(field.GetValue(instance));
								if (field.IsInitOnly) {
									// The field is readonly. We can cache its value.
									state.Dup();
									state.RawSetField(cachedResultStorage, key);
								}
							}
						}
						return 1;

					} else if (mbr is EventInfo @event) {
						if (targetIsType) {
							if (@event.AddMethod!.IsStatic) {
								state.Push(new EventHandle(@event, null));
								state.Dup();
								state.RawSetField(cachedResultStorage, key);
								// This event reference can be cached since it's static for better optimization.
								return 1;
							} else {
								return state.Error(MakeStaticAccessError("Event", key, false));
							}
						} else {
							if (@event.AddMethod!.IsStatic) {
								return state.Error(MakeStaticAccessError("Event", key, true));
							} else {
								state.TryToObject(1, out object? instance);
								state.Push(new EventHandle(@event, instance));
								return 1;
							}
						}

					} else {
						return state.Error($"Internal error: '{key}' from {type.FullName} was associated with unsupported member type {mbr.GetType().Name}. This is not your mistake; please contact whoever made the program you are writing a script for.");
					}
				}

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

				// TODO:
				// Should __newindex also access Item (the indexer in C#)?

				state.AssertIsString("memberName", 2, false);
				string key = state.ToStringExplicit(2, false)!;

				if (type.IsEnum) {
					// Special case.
					return state.Error(RejectionReasonHelpers.MakeErrorMessage(RejectionReason.ReadOrWriteOnly, type.Name, key, false));
				}

				if (!state.CheckStack(6)) return state.Error("Stack overflow!");

				// [3] is the value.

				// Try reading from cache. We store the cache in an upvalue.
				void* cacheIndex = (void*)type.TypeHandle.Value;
				LuauType thisTypeStorageType = state.RawGetP(LuauState.UpvalueIndex(1), cacheIndex); // Reads this type in the upvalue, which is a table
				int cachedResultStorage = state.GetTop();

				if (thisTypeStorageType == LuauType.Nil) {
					// We have no storage for this type yet. Make a storage table.
					state.Pop();
					state.NewTable(0, 8);
					state.Dup();
					state.RawSetP(LuauState.UpvalueIndex(1), cacheIndex);
				} else {
					// But if we do have storage, try reading what is stored.
					LuauType readCacheType = state.RawGetField(-1, key);
					if (readCacheType == LuauType.Table) {
						// A table indicates a stored property method. Unlike __index, this is always called, so it's just
						// two values instead: {isStatic, function}
						state.RawGetI(-1, 1);
						bool isStatic = state.ToBooleanExplicit(-1);
						state.Pop();

						if (isStatic != targetIsType) return state.Error(MakeStaticAccessError("Property", key, isStatic));

						state.RawGetI(-1, 2); // Push function
						if (!isStatic) state.PushValue(1); // Push this
						state.PushValue(3); // Push value
						state.Call(isStatic ? 1 : 2, 1); // Call function with 1 return value
						return 0;

					} else if (readCacheType is LuauType.Integer) {
						// A number indicates a cached rejection reason.
						RejectionReason cachedRejectionReason = (RejectionReason)state.ToIntegerExplicit(-1);
						return state.Error(cachedRejectionReason.MakeErrorMessage(type.Name, key, false));

					} else {
						// Any other non-nil type indicates a cached literal.
						return state.Error("Something cached a literal value in a setter, which makes no sense. This is an error in the program you are writing a script for.");

					}
				}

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


					if (mbr is PropertyInfo property) {
						if (property.SetMethod == null) {
							lastRejectionReason = RejectionReason.ReadOrWriteOnly;
							break;
						}

						MethodInfo setter = property.SetMethod;
						bool isStatic = setter.IsStatic;
						
						state.PushCFunction(MethodAdapter.MakeAdapter(setter), setter.Name, 0);
						state.NewArray(2);

						state.PushBoolean(isStatic);
						state.RawSetI(-2, 1);

						state.PushValue(-2);
						state.RawSetI(-2, 2);

						state.RawSetField(cachedResultStorage, key);

						// Function is on the stack now.
						if (isStatic != targetIsType) return state.Error(MakeStaticAccessError("Property", key, isStatic));
						if (!isStatic) state.PushValue(1); // Push this
						state.PushValue(3); // Push value
						state.Call(isStatic ? 1 : 2, 0);
						return 0;

					} else if (mbr is FieldInfo field) {
						if (targetIsType) {
							if (field.IsStatic) {
								if (field.IsLiteral) return state.Error($"Field '{key}' is a compiled constant. Its value cannot be changed.");
								if (field.IsInitOnly) return state.Error($"Field '{key}' is read-only. Its value cannot be changed.");
								state.TryToObject(3, out object? result);
								field.SetValue(null, result);
							} else {
								return state.Error(MakeStaticAccessError("Field", key, false));
							}
						} else {
							if (field.IsStatic) {
								return state.Error(MakeStaticAccessError("Field", key, true));
							} else {
								if (field.IsInitOnly) return state.Error($"Field '{key}' is read-only. Its value cannot be changed.");
								state.TryToObject(1, out object? instance);
								state.TryToObject(3, out object? result);
								field.SetValue(instance, result);
							}
						}
						return 0;

					} else {
						return state.Error($"Internal error: '{key}' from {type.FullName} was associated with unsupported member type {mbr.GetType().Name}. This is not your mistake; please contact whoever made the program you are writing a script for.");
					}
				}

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

				if (!state.CheckStack(1)) return state.Error("Stack overflow!");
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
				// In this case, we don't actually care about static vs. instance.
				// Type:IsA(OtherType) is valid.
				Type? userdataType = state.TypeOfUserdata(1);
				if (userdataType == null) return state.Error($"{nameof(IsEnum)}() must be called on an instance, or on a type declaration.");
				if (!state.CheckStack(1)) return state.Error("Stack overflow!");
				state.PushBoolean(userdataType.IsEnum);
				return 1;
			} finally {
				state.ExitLock();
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
				state.PushBoolean((testValue & joinedOtherValues) == 0);
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		[UnmanagedCallersOnly]
		private static int GetName(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				state.TryToObject(1, out Enum? boxedEnum);
				if (boxedEnum == null) return state.Error($"Unexpected type for parameter 'self' (expected any Enum, got {state.RichTypeNameOf(1)}).");
				state.PushString(Enum.GetName(boxedEnum.GetType(), boxedEnum));
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		#endregion

		#endregion

	}
}
