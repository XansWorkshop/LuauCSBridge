using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Reflection;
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

			state.PushInteger((long)OperatorExposer.Operator.Equals);
			state.PushCFunctionPtr(&UniversalOperatorMetamethod, "__lt", 1);
			state.SetField(metatable, "__eq");

			state.PushInteger((long)OperatorExposer.Operator.LessThan);
			state.PushCFunctionPtr(&UniversalOperatorMetamethod, "__lt", 1);
			state.SetField(metatable, "__lt");

			state.PushInteger((long)OperatorExposer.Operator.LessEqual);
			state.PushCFunctionPtr(&UniversalOperatorMetamethod, "__le", 1);
			state.SetField(metatable, "__le");

			state.PushInteger((long)OperatorExposer.Operator.Add);
			state.PushCFunctionPtr(&UniversalOperatorMetamethod, "__add", 1);
			state.SetField(metatable, "__add");

			state.PushInteger((long)OperatorExposer.Operator.Subtract);
			state.PushCFunctionPtr(&UniversalOperatorMetamethod, "__sub", 1);
			state.SetField(metatable, "__sub");

			state.PushInteger((long)OperatorExposer.Operator.Multiply);
			state.PushCFunctionPtr(&UniversalOperatorMetamethod, "__mul", 1);
			state.SetField(metatable, "__mul");

			state.PushInteger((long)OperatorExposer.Operator.Divide);
			state.PushCFunctionPtr(&UniversalOperatorMetamethod, "__div", 1);
			state.SetField(metatable, "__div");

			state.PushInteger((long)OperatorExposer.Operator.UnaryMinus);
			state.PushCFunctionPtr(&UniversalOperatorMetamethod, "__unm", 1);
			state.SetField(metatable, "__unm");

			state.PushInteger((long)OperatorExposer.Operator.Modulus);
			state.PushCFunctionPtr(&UniversalOperatorMetamethod, "__mod", 1);
			state.SetField(metatable, "__mod");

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

			// Part of my fork of Luau. Used to make __type call out to an injected shim method that returns a string.
			// In base Luau this does nothing so it's safe to keep here.
			state.PushBoolean(true);
			state.RawSetField(metatable, "__type");

			NativeBindings.xan_setTypeMetamethodShim(&TypeNameShim);

			state.SetTableReadOnly(metatable, true);
			// Metatable is on the stack here.
		}

		#region Core Metamethods

		/// <summary>
		/// Uses one upvalue for a value of <see cref="OperatorExposer.Operator"/>
		/// </summary>
		/// <param name="L"></param>
		/// <returns></returns>
		[UnmanagedCallersOnly]
		private static int UniversalOperatorMetamethod(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				OperatorExposer.Operator @operator = (OperatorExposer.Operator)state.ToInteger(LuauState.UpvalueIndex(1));
				Func<LuauState, int> function = OperatorExposer.GetOperatorFrom(state, @operator);
				return function(state);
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
				state.PushString(self?.ToString() ?? "null");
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
				object? value = null;
				state.ToObjectOrLuauError("self", 1, ref value);
				int tag = state.GetUserdataTag(1);
				if (tag == LuauTypeStorage.USERDATA_TAG_CSHARP_TYPE_DECLARATION) {
					return state.Error("Iterators are not static. To iterate over an object, it must be an instance of that type, not the type declaration itself.");
				}
				if (value is IEnumerable enumerable) {
					bool canIterate = false;
					Type type = value.GetType();
					foreach (MemberAccessMarshal marshal in LuauState.CSharpMemberAllowance) {
						if (marshal.OnCheckingIteratorCompatibility(type)) {
							canIterate = true;
							break;
						}
					}
					if (canIterate) {
						return LuauIterator.PushIteratorToLuauStack(state, enumerable);
					}
				}
				return state.Error("This type is not enumerable; you cannot iterate over it in a for loop.");
			} finally {
				state.ExitLock();
			}
		}


		[UnmanagedCallersOnly]
		private static byte* TypeNameShim(PLuaState L, int tag) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				Type? type = state.TypeOfUserdata(1);
				if (type != null) {
					return UnmanagedStringCache.GetUnmanagedInternPtr(type.Name);
				} else {
					return null;
				}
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

				// Try reading from cache. We store the cache in an upvalue.
				void* cacheIndex = (void*)type.TypeHandle.Value;
				LuauType thisTypeStorageType = state.RawGetP(LuauState.UpvalueIndex(1), cacheIndex); // Reads this type in the upvalue, which is a table

				if (thisTypeStorageType == LuauType.Function) {
					// If a function is cached, that's the constructor.
					// Overwrite the first slot so it's at the bottom, in the correct place for a call.
					state.Replace(1);
					// And the number of arguments is whatever is provided.
					state.Call(state.GetTop(), 1);
					return 1;

				} else if (thisTypeStorageType is LuauType.Number or LuauType.Integer) {
					// Cached failure type.
					RejectionReason cachedRejectionReason = (RejectionReason)state.ToInteger(-1);
					return state.Error(cachedRejectionReason.MakeErrorMessage(type.Name, string.Empty, false));
				}

				// At this point, nothing is cached.
				ImmutableArray<MemberAccessMarshal> allowance = LuauState.CSharpMemberAllowance;
				RejectionReason lastRejectionReason = RejectionReason.NotCreatable;
				for (int i = 0; i < allowance.Length; i++) {
					MemberAccessMarshal marshal = allowance[i];
					ConstructorInfo? ctor = marshal.OnTypeConstructed(type, out lastRejectionReason);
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
					state.Call(state.GetTop() - 1, 1);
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
				if (!state.CheckStack(6)) {
					// +6 is the greatest size the stack ever gets to in this method.
					return state.Error("Stack overflow!");
				}

				Type? type = state.TypeOfUserdata(1);
				if (type == null) return state.Error("This __index metamethod can only be used on an instance of a C# type, or a type table.");
				bool targetIsType = state.GetUserdataTag(1) == LuauTypeStorage.USERDATA_TAG_CSHARP_TYPE_DECLARATION;

				// TODO:
				// Should __index also access Item (the indexer in C#)?

				state.AssertIsString("memberName", 2, false);
				string key = state.ToString(2, false)!;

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
						bool shouldCall = state.ToBoolean(-1);
						state.Pop();

						state.RawGetI(-1, 2);
						bool isStatic = state.ToBoolean(-1);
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

					} else if (readCacheType is LuauType.Number or LuauType.Integer) {
						// A number indicates a cached rejection reason.
						RejectionReason cachedRejectionReason = (RejectionReason)state.ToInteger(-1);
						return state.Error(cachedRejectionReason.MakeErrorMessage(type.Name, key, true));

					} else if (readCacheType is not LuauType.Nil and not LuauType.None) {
						// Any other non-nil type indicates a cached literal.
						return 1;

					}
				}

				// At this point, nothing is cached.
				ImmutableArray<MemberAccessMarshal> allowance = LuauState.CSharpMemberAllowance;
				RejectionReason lastRejectionReason = RejectionReason.NoSuchMember;
				for (int i = 0; i < allowance.Length; i++) {
					MemberAccessMarshal marshal = allowance[i];
					if (!marshal.TypeProvidesAnyMembers(type)) continue;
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
								state.Push(field.GetValue(null));
								// Wait: Possible optimization.
								if (field.IsLiteral || field.IsInitOnly) {
									// The field is either const or readonly. We can cache its value.
									state.Dup();
									state.RawSetField(cachedResultStorage, key);
								}
							} else {
								return state.Error(MakeStaticAccessError("Field", key, false));
							}
						} else {
							if (field.IsStatic) {
								return state.Error(MakeStaticAccessError("Field", key, true));
							} else {
								state.TryToObject(1, out object? instance);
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
				if (!state.CheckStack(6)) {
					// Kind of an arbitrary number.
					return state.Error("Stack overflow!");
				}

				Type? type = state.TypeOfUserdata(1);
				if (type == null) return state.Error("This __newindex metamethod can only be used on an instance of a C# type, or a type table.");
				bool targetIsType = state.GetUserdataTag(1) == LuauTypeStorage.USERDATA_TAG_CSHARP_TYPE_DECLARATION;

				// TODO:
				// Should __newindex also access Item (the indexer in C#)?

				state.AssertIsString("memberName", 2, false);
				string key = state.ToString(2, false)!;

				// 3 is the value.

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
						bool isStatic = state.ToBoolean(-1);
						state.Pop();

						if (isStatic != targetIsType) return state.Error(MakeStaticAccessError("Property", key, isStatic));

						state.RawGetI(-1, 2); // Push function
						if (!isStatic) state.PushValue(1); // Push this
						state.PushValue(3); // Push value
						state.Call(isStatic ? 1 : 2, 1); // Call function with 1 return value
						return 0;

					} else if (readCacheType is LuauType.Number or LuauType.Integer) {
						// A number indicates a cached rejection reason.
						RejectionReason cachedRejectionReason = (RejectionReason)state.ToInteger(-1);
						return state.Error(cachedRejectionReason.MakeErrorMessage(type.Name, key, false));

					} else {
						// Any other non-nil type indicates a cached literal.
						return state.Error("Something cached a literal value in a setter, which makes no sense. This is an error in the program you are writing a script for.");

					}
				}

				// At this point, nothing is cached.
				ImmutableArray<MemberAccessMarshal> allowance = LuauState.CSharpMemberAllowance;
				RejectionReason lastRejectionReason = RejectionReason.NoSuchMember;
				for (int i = 0; i < allowance.Length; i++) {
					MemberAccessMarshal marshal = allowance[i];
					if (!marshal.TypeProvidesAnyMembers(type)) continue;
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

	}
}
