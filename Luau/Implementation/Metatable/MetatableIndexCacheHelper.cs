using System;
using System.Collections.Generic;
using System.Diagnostics.Metrics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

using Luau.API;
using Luau.API.Access;
using Luau.API.Attributes;
using Luau.API.Delegates;
using Luau.API.Types;
using Luau.Implementation.Wrapper;
using Luau.Native;

namespace Luau.Implementation.Metatable {

	/// <summary>
	/// A helper class which assists in caching members for <c>__index</c> and <c>__newindex</c> to avoid needing to perform
	/// expensive lookups across <see cref="MemberAccessMarshal"/>s and <see cref="MethodAdapter"/>.
	/// </summary>
	internal unsafe static class MetatableIndexCacheHelper {

		/// <summary>
		/// Pushes the data of this cache to the Luau stack. Returns the amount of values pushed to the stack. The ones complement of the rejection reason
		/// is returned (a negative value) if access was denied to a member. If <see cref="RejectionReason.None"/> is stored, the cache was empty.
		/// <para/>
		/// <list type="table">
		/// 
		/// <item>
		/// <term><see cref="CacheKind.Literal"/></term>
		/// <description>The value is pushed to the stack directly.</description>
		/// </item>
		/// 
		/// <item>
		/// <term><see cref="CacheKind.Property"/></term>
		/// <description>The C Closure of the method (getter/setter) is pushed. If the member is not static, <c>this</c> is pushed (stack index 1) afterwards. If this is not
		/// an indexer, the value is pushed. Finally, the method is called, and its return value (if any) is pushed onto the stack.</description>
		/// </item>
		/// 
		/// <item>
		/// <term><see cref="CacheKind.Closure"/></term>
		/// <description>The C Closure of the method is pushed.</description>
		/// </item>
		/// 
		/// <item>
		/// <term><see cref="CacheKind.InstanceEvent"/></term>
		/// <description><c>this</c> is read from stack index 1 to construct a new <see cref="EventHandle"/>, which is then pushed to the Luau stack.</description>
		/// </item>
		/// 
		/// <item>
		/// <term><see cref="CacheKind.InstanceField"/></term>
		/// <description><c>this</c> is read from stack index 1 (where needed), and the value of the field is pushed onto the Luau stack.</description>
		/// </item>
		/// 
		/// </list>
		/// </summary>
		/// <param name="state">The <see cref="LuauState"/> that was called.</param>
		/// <param name="owner">The type of the object that this was called on.</param>
		/// <param name="isIndex">If <see langword="true"/>, this is running in <c>__index</c>. Otherwise, it is running in <c>__newindex</c>.</param>
		public static int TryPerformCachedOperation(LuauState state, TypeWrapper owner, bool isIndex) {
			// 6 for index, 2 for newindex
			if (!state.CheckStack(6)) return state.Error("Stack overflow! Unable to allocate necessary space to perform operation.");

			void* cacheIndex = (void*)owner.Handle;
			LuauType thisTypeStorageType = state.RawGetP(LuauState.UpvalueIndex(1), cacheIndex); // Reads this type in the upvalue, which is a table
			if (thisTypeStorageType == LuauType.Nil) {
				state.Pop();
				state.NewTable(0, 16);
				state.RawSetP(LuauState.UpvalueIndex(1), cacheIndex);
				return (int)(~RejectionReason.None);
			}

			string mbrName = state.ToStringExplicit(2, false)!;
			LuauType memberTableType = state.RawGetField(-1, mbrName);
			state.Replace(-2); // Replaces the upvalue table (on the stack) with the member table.
			if (memberTableType == LuauType.Nil) {
				state.Pop();
				return (int)(~RejectionReason.None);
			} else if (memberTableType == LuauType.Integer) {
				RejectionReason reason = (RejectionReason)state.ToIntegerExplicit(-1);
				state.Pop();
				return (int)(~reason);
			} else {
				int table = state.GetTop();
				CacheKind kind = (CacheKind)QuickReadInt(state, table, 1);

				if (kind == CacheKind.Literal) {
					// {kind, literal}
					state.RawGetI(table, 2);
					return 1;

				} else if (kind == CacheKind.Property) {
					// {kind, getter (GCHandle pointer to LuauCFunction), setter, name, isStatic}
					ssize_t getterPtr = (ssize_t)QuickReadInt(state, table, 2);
					ssize_t setterPtr = (ssize_t)QuickReadInt(state, table, 3);
					string name = QuickReadString(state, table, 4)!;
					bool isStatic = QuickReadBoolean(state, table, 5);

					ssize_t target = isIndex ? getterPtr : setterPtr;
					if (target == 0) return state.Error(RejectionReasonHelpers.MakeErrorMessage(RejectionReason.ReadOrWriteOnly, owner.FullName, mbrName, isIndex));

					GCHandle handle = GCHandle.FromIntPtr(target);
					if (!handle.IsAllocated) return state.Error("GCHandle to property was not allocated.");
					if (handle.Target is not LuauCFunction function) return state.Error("GCHandle does not point to a C function.");

					state.Push(owner);
					state.PushCFunction(function, name, 1); // method (with type as upvalue for :Call() validation)
					if (!isStatic) state.PushValue(1);      // this
					if (!isIndex) state.PushValue(3);       // value
					int argN = (isStatic ? 0 : 1) + (isIndex ? 0 : 1);
					int retN = (isIndex ? 1 : 0);
					state.Call(argN, retN);
					return retN;

				} else if (kind == CacheKind.Closure) {
					// {kind, method (GCHandle pointer to LuauCFunction), name, isFnPtr}
					ssize_t methodPtr = (ssize_t)QuickReadInt(state, table, 2);
					string name = QuickReadString(state, table, 3)!;
					bool isFnPtr = QuickReadBoolean(state, table, 4);

					if (methodPtr == 0) return state.Error("GCHandle to method was null or not allocated.");

					if (isIndex) {
						if (isFnPtr) {
							state.Push(owner);
							state.PushCFunctionPtr((delegate* unmanaged<PLuaState, int>)methodPtr, name, 1);
						} else {
							GCHandle handle = GCHandle.FromIntPtr(methodPtr);
							if (!handle.IsAllocated) return state.Error("GCHandle to method was null or not allocated.");
							if (handle.Target is not LuauCFunction function) return state.Error("GCHandle does not point to a C function.");

							state.Push(owner);
							state.PushCFunction(function, name, 1);
						}
						return 1;
					} else {
						return state.Error(RejectionReasonHelpers.MakeErrorMessage(RejectionReason.MemberNotVariable, owner.FullName, mbrName, isIndex));
					}

				} else if (kind == CacheKind.InstanceField) {
					// {kind, field (GCHandle to FieldInfo)}
					ssize_t fieldInfoPtr = (ssize_t)QuickReadInt(state, table, 2);

					if (fieldInfoPtr == 0) return state.Error("GCHandle to field was null or not allocated.");
					GCHandle handle = GCHandle.FromIntPtr(fieldInfoPtr);
					if (!handle.IsAllocated) return state.Error("GCHandle to field was null or not allocated.");
					if (handle.Target is not FieldInfo field) return state.Error("GCHandle does not point to a FieldInfo.");

					object? @this = null;
					if (!field.IsStatic) state.TryToObject(1, owner, out @this);
					// ^ Always succeeds, owner is acquired from the type of [1].

					if (isIndex) {
						state.Push(field.GetValue(@this));
						return 1;
					} else {
						state.ToObjectOrLuauError(
							"value", 3, 
							field.FieldType, 
							out object? value, 
							checkedArithmetic: true, 
							allowNil: field.GetCustomAttribute<AllowNilAttribute>() != null, 
							errorFormatType: "Invalid type for property '{0}' (expected {1}, got {2})."
						);
						field.SetValue(@this, value);
						return 0;
					}

				} else if (kind == CacheKind.InstanceEvent) {
					// {kind, event (GCHandle to EventInfo), isStatic}
					ssize_t eventInfoPtr = (ssize_t)QuickReadInt(state, table, 2);
					bool isStatic = QuickReadBoolean(state, table, 3);

					if (eventInfoPtr == 0) return state.Error("GCHandle to field was null or not allocated.");
					GCHandle handle = GCHandle.FromIntPtr(eventInfoPtr);
					if (!handle.IsAllocated) return state.Error("GCHandle to field was null or not allocated.");
					if (handle.Target is not EventInfo @event) return state.Error("GCHandle does not point to an EventInfo.");

					object? @this = null;
					if (!isStatic) state.TryToObject(1, owner, out @this);
					// ^ Always succeeds, owner is acquired from the type of [1].

					if (isIndex) {
						EventHandle eventHandle = new EventHandle(@event, @this);
						state.Push(eventHandle);
						return 1;
					} else {
						return state.Error(RejectionReasonHelpers.MakeErrorMessage(RejectionReason.MemberNotVariable, owner.FullName, mbrName, isIndex));
					}
				}

				throw new InvalidOperationException("Unrecognized cache type.");
			}
		}

		/// <summary>
		/// Reads a value from a table at the provided <paramref name="table"/> stack index, and returns it as a <see cref="long"/>,
		/// leaving the stack unchanged.
		/// </summary>
		/// <param name="state">The <see cref="LuauState"/> to read from.</param>
		/// <param name="table">The index of the table on the Luau stack.</param>
		/// <param name="index">The index of the value in the table to read.</param>
		/// <returns></returns>
		private static long QuickReadInt(LuauState state, int table, int index) {
			state.RawGetI(table, index);
			long value = state.ToIntegerExplicit(-1);
			state.Pop();
			return value;
		}

		/// <summary>
		/// Reads a value from a table at the provided <paramref name="table"/> stack index, and returns it as a <see cref="string"/>,
		/// leaving the stack unchanged.
		/// </summary>
		/// <param name="state">The <see cref="LuauState"/> to read from.</param>
		/// <param name="table">The index of the table on the Luau stack.</param>
		/// <param name="index">The index of the value in the table to read.</param>
		/// <returns></returns>
		private static string? QuickReadString(LuauState state, int table, int index) {
			state.RawGetI(table, index);
			string? value = state.ToStringExplicit(-1, false);
			state.Pop();
			return value;
		}

		/// <summary>
		/// Reads a value from a table at the provided <paramref name="table"/> stack index, and returns it as a <see cref="bool"/>,
		/// leaving the stack unchanged.
		/// </summary>
		/// <param name="state">The <see cref="LuauState"/> to read from.</param>
		/// <param name="table">The index of the table on the Luau stack.</param>
		/// <param name="index">The index of the value in the table to read.</param>
		/// <returns></returns>
		private static bool QuickReadBoolean(LuauState state, int table, int index) {
			state.RawGetI(table, index);
			bool value = state.ToBooleanExplicit(-1);
			state.Pop();
			return value;
		}

		/// <summary>
		/// Helper method which allocates a <see cref="GCHandle"/> to the adapter method corresponding to <paramref name="method"/>.
		/// <para/>
		/// If the method signature is compatible, this will also handle conversion into a direct C Closure.
		/// </summary>
		/// <param name="method"></param>
		/// <param name="isRawPointer">If true, the returned value is a direct function pointer, not a GCHandle.</param>
		/// <returns></returns>
		private static long MakeHandleToMethodOrNil(MethodInfo? method, out bool isRawPointer) {
			isRawPointer = false;
			if (method == null) return 0;

			LuauCFunction? function;
			if (method.GetCustomAttribute<UnmanagedCallersOnlyAttribute>() != null) {
				ParameterInfo[] parameters = method.GetParameters();
				if (parameters.Length == 1 && method.ReturnType == typeof(int) && parameters[0].ParameterType == typeof(PLuaState)) {
					// See below for why this code pattern is used.
					isRawPointer = true;
					return method.MethodHandle.GetFunctionPointer();
				} else {
					throw new NotSupportedException($"The provided method is UnmanagedCallersOnly, but does not match the signature required for a direct Luau C Closure (must have one parameter of type {typeof(PLuaState).Name}, and return int).");
				}
			} else {
				function = MethodAdapter.MakeAdapter(method);
			}
			return GCHandle.ToIntPtr(GCHandle.Alloc(function));
		}

		/// <summary>
		/// Helper method which allocates a <see cref="GCHandle"/> to the <paramref name="object"/>.
		/// </summary>
		/// <param name="object"></param>
		/// <returns></returns>
		private static long MakeHandleToObject(object @object) {
			ArgumentNullException.ThrowIfNull(@object);
			return GCHandle.ToIntPtr(GCHandle.Alloc(@object));
		}

		/// <summary>
		/// Initializes the datablock, ensuring that the storage table exists and can be queried. Pushes it to the stack.
		/// </summary>
		/// <param name="state">The <see cref="LuauState"/> handling the call.</param>
		/// <param name="owner">The <see cref="TypeWrapper"/> of the type that the data should be cached for.</param>
		/// <returns></returns>
		private static void Initialize(LuauState state, TypeWrapper owner) {
			void* cacheIndex = (void*)owner.Handle;
			LuauType thisTypeStorageType = state.RawGetP(LuauState.UpvalueIndex(1), cacheIndex); // Reads this type in the upvalue, which is a table
			if (thisTypeStorageType == LuauType.Nil) {
				state.Pop();
				state.NewTable(0, 16);
				state.Dup();
				state.RawSetP(LuauState.UpvalueIndex(1), cacheIndex);
			}
		}

		/// <summary>
		/// Stores a rejection reason for failing to read a member.
		/// </summary>
		/// <param name="state">The <see cref="LuauState"/> to read from.</param>
		/// <param name="owner">The type of the object being operated upon.</param>
		/// <param name="reason">The reason the member lookup failed.</param>
		/// <param name="key">The name that was used to find this member.</param>
		/// 
		public static void StoreRejectionReason(LuauState state, TypeWrapper owner, RejectionReason reason, string key) {
			Initialize(state, owner);
			state.PushInteger((long)reason);
			state.RawSetField(-2, key);
		}

		/// <summary>
		/// Stores the data associated with a property for the cache. Afterwards, <see cref="TryPerformCachedOperation"/> can be used.
		/// </summary>
		/// <param name="state">The <see cref="LuauState"/> to read from.</param>
		/// <param name="owner">The type of the object being operated upon.</param>
		/// <param name="property">The property to cache.</param>
		/// <param name="key">The name that was used to find this property.</param>
		public static void StoreProperty(LuauState state, TypeWrapper owner, PropertyInfo property, string key) {
			// {kind, getter (GCHandle pointer to LuauCFunction), setter, name, isStatic}
			Initialize(state, owner);
			MethodInfo? getter = property.GetMethod;
			MethodInfo? setter = property.SetMethod;
			bool isStatic = (getter ?? setter)!.IsStatic;

			state.NewArray(5);

			state.PushInteger((long)CacheKind.Property);
			state.RawSetI(-2, 1);

			state.PushInteger(MakeHandleToMethodOrNil(getter, out _));
			state.RawSetI(-2, 2);

			state.PushInteger(MakeHandleToMethodOrNil(setter, out _));
			state.RawSetI(-2, 3);

			state.PushString(key);
			state.RawSetI(-2, 4);

			state.PushBoolean(isStatic);
			state.RawSetI(-2, 5);

			state.RawSetField(-2, key);
		}

		/// <summary>
		/// Stores the data associated with a method for the cache. Afterwards, <see cref="TryPerformCachedOperation"/> can be used.
		/// </summary>
		/// <param name="state">The <see cref="LuauState"/> to read from.</param>
		/// <param name="owner">The type of the object being operated upon.</param>
		/// <param name="method">The method to cache.</param>
		/// <param name="key">The name that was used to find this method.</param>
		public static void StoreMethod(LuauState state, TypeWrapper owner, MethodInfo method, string key) {
			// {kind, method (GCHandle pointer to LuauCFunction), name, isRawPointer}
			Initialize(state, owner);

			state.NewArray(3);

			state.PushInteger((long)CacheKind.Closure);
			state.RawSetI(-2, 1);

			state.PushInteger(MakeHandleToMethodOrNil(method, out bool isFnPtr));
			state.RawSetI(-2, 2);

			state.PushString(key);
			state.RawSetI(-2, 3);

			state.PushBoolean(isFnPtr);
			state.RawSetI(-2, 4);

			state.RawSetField(-2, key);
		}

		/// <summary>
		/// Stores the data associated with a field for the cache. Afterwards, <see cref="TryPerformCachedOperation"/> can be used.
		/// </summary>
		/// <param name="state">The <see cref="LuauState"/> to read from.</param>
		/// <param name="owner">The type of the object being operated upon.</param>
		/// <param name="field">The field to cache.</param>
		/// <param name="key">The name that was used to find this field.</param>
		public static void StoreField(LuauState state, TypeWrapper owner, FieldInfo field, string key) {
			// {kind, literal}
			// {kind, field (GCHandle to FieldInfo)}
			Initialize(state, owner);

			state.NewArray(2);

			if (field.IsInitOnly || field.IsLiteral) {
				state.PushInteger((long)CacheKind.Literal);
				state.RawSetI(-2, 1);

				if (field.IsLiteral) {
					state.Push(field.GetRawConstantValue());
					state.RawSetI(-2, 2);
				} else if (field.IsStatic) {
					state.Push(field.GetValue(null));
					state.RawSetI(-2, 2);
				} else {
					state.TryToObject(1, owner, out object? @this); // Always works.
					state.Push(field.GetValue(@this));
					state.RawSetI(-2, 2);
				}

			} else {
				state.PushInteger((long)CacheKind.InstanceField);
				state.RawSetI(-2, 1);

				state.PushInteger(MakeHandleToObject(field));
				state.RawSetI(-2, 2);
			}

			state.RawSetField(-2, key);
		}

		/// <summary>
		/// Stores the data associated with a event for the cache. Afterwards, <see cref="TryPerformCachedOperation"/> can be used.
		/// </summary>
		/// <param name="state">The <see cref="LuauState"/> to read from.</param>
		/// <param name="owner">The type of the object being operated upon.</param>
		/// <param name="event">The event to cache.</param>
		/// <param name="key">The name that was used to find this event.</param>
		public static void StoreEvent(LuauState state, TypeWrapper owner, EventInfo @event, string key) {
			// {kind, field (GCHandle to EventInfo), isStatic}
			Initialize(state, owner);
			MethodInfo? adder = @event.AddMethod;
			MethodInfo? remover = @event.RemoveMethod;
			bool isStatic = (adder ?? remover)!.IsStatic;

			state.NewArray(3);

			if (isStatic) {
				state.PushInteger((long)CacheKind.Literal);
				state.RawSetI(-2, 1);

				state.Push(new EventHandle(@event, null));
				state.RawSetI(-2, 2);

				state.PushBoolean(true);
				state.RawSetI(-2, 3);

			} else {
				state.PushInteger((long)CacheKind.InstanceEvent);
				state.RawSetI(-2, 1);

				state.PushInteger(MakeHandleToObject(@event));
				state.RawSetI(-2, 2);

				state.PushBoolean(false);
				state.RawSetI(-2, 3);
			}

			state.RawSetField(-2, key);
		}

		private static string MakeStaticAccessError(string kind, string member, bool isInstanceAccessingStaticMember) {
			string start = $"{kind} '{member}' is";
			if (isInstanceAccessingStaticMember) {
				return $"{start} static. You must access it from the type declaration itself, not on an instance of this type.";
			} else {
				return $"{start} an instance member. You must access it on an instance of this type, not on the type declaration itself.";
			}
		}

		internal enum CacheKind {
			/// <summary>
			/// This cache is not valid.
			/// </summary>
			Invalid,

			/// <summary>
			/// This cache stores a literal (constant or readonly) value.
			/// This may also store cached instances like <see cref="EventHandle"/>s for static events.
			/// </summary>
			Literal,

			/// <summary>
			/// This cache stores the functions for a property's getter and setter.
			/// </summary>
			Property,

			/// <summary>
			/// This cache stores a Luau function or C# method.
			/// </summary>
			Closure,

			/// <summary>
			/// This cache stores a <see cref="FieldInfo"/> for an instance field.
			/// </summary>
			InstanceField,

			/// <summary>
			/// This cache stores an <see cref="EventInfo"/>, to be used in the constructor of an <see cref="EventHandle"/> for a specific instance.
			/// </summary>
			InstanceEvent,

		}
	}
}
