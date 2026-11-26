
using System;
using System.Collections;
using System.Collections.Immutable;
using System.CodeDom.Compiler;

using Luau.API.Access;

namespace Luau.API.Types {
	partial class StrongFunctionReference {
		private static bool IsArrayNotBuffer<T>() => typeof(T).IsArray && typeof(T) != typeof(byte[]);
		private static bool IsImmutableArrayNotBuffer<T>() => typeof(T).IsConstructedGenericType && typeof(T).GetGenericTypeDefinition() == typeof(ImmutableArray<>) && typeof(T) != typeof(ImmutableArray<byte>);

		/// <summary>
		/// Invokes this function using the provided parameter types and return type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public TReturn? CallReturning<T1, TReturn>(T1? t1) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				int oldTop = State.GetTop();
				PushToStack();
				int argN = 0;
				if (t1 != null) {
					if (IsArrayNotBuffer<T1>()) {
						Array asArray = (Array)(object)t1;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T1>()) {
						IList asList = (IList)t1;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t1);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				State.Call(argN, LuauState.LUA_MULTRET);
				int returnCount = State.GetTop() - oldTop;

				TReturn? retval;
				if (ValueTupleAccessor.IsValueTupleType(typeof(TReturn))) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
				} else if (typeof(TReturn).IsArray) {
					Array result = Array.CreateInstanceFromArrayType(typeof(TReturn), returnCount);
					State.TryToManyObjectsArray(-returnCount, ref result, allowUnsafePartialCommit: true);
					retval = (TReturn)(object)result;
				// No ImmutableArray here. No way to do it nongenerically, want to avoid reflection
				} else {
					State.TryToObject(-1, out retval);
				}
				return retval;
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Invokes this function using the provided parameter types.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public void Call<T1>(T1? t1) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				PushToStack();
				int argN = 0;
				if (t1 != null) {
					if (IsArrayNotBuffer<T1>()) {
						Array asArray = (Array)(object)t1;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T1>()) {
						IList asList = (IList)t1;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t1);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				State.Call(argN, 0);
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Invokes this function using the provided parameter types and return type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public TReturn? CallReturning<T1, T2, TReturn>(T1? t1, T2? t2) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				int oldTop = State.GetTop();
				PushToStack();
				int argN = 0;
				if (t1 != null) {
					if (IsArrayNotBuffer<T1>()) {
						Array asArray = (Array)(object)t1;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T1>()) {
						IList asList = (IList)t1;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t1);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t2 != null) {
					if (IsArrayNotBuffer<T2>()) {
						Array asArray = (Array)(object)t2;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T2>()) {
						IList asList = (IList)t2;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t2);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				State.Call(argN, LuauState.LUA_MULTRET);
				int returnCount = State.GetTop() - oldTop;

				TReturn? retval;
				if (ValueTupleAccessor.IsValueTupleType(typeof(TReturn))) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
				} else if (typeof(TReturn).IsArray) {
					Array result = Array.CreateInstanceFromArrayType(typeof(TReturn), returnCount);
					State.TryToManyObjectsArray(-returnCount, ref result, allowUnsafePartialCommit: true);
					retval = (TReturn)(object)result;
				// No ImmutableArray here. No way to do it nongenerically, want to avoid reflection
				} else {
					State.TryToObject(-1, out retval);
				}
				return retval;
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Invokes this function using the provided parameter types.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public void Call<T1, T2>(T1? t1, T2? t2) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				PushToStack();
				int argN = 0;
				if (t1 != null) {
					if (IsArrayNotBuffer<T1>()) {
						Array asArray = (Array)(object)t1;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T1>()) {
						IList asList = (IList)t1;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t1);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t2 != null) {
					if (IsArrayNotBuffer<T2>()) {
						Array asArray = (Array)(object)t2;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T2>()) {
						IList asList = (IList)t2;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t2);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				State.Call(argN, 0);
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Invokes this function using the provided parameter types and return type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public TReturn? CallReturning<T1, T2, T3, TReturn>(T1? t1, T2? t2, T3? t3) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				int oldTop = State.GetTop();
				PushToStack();
				int argN = 0;
				if (t1 != null) {
					if (IsArrayNotBuffer<T1>()) {
						Array asArray = (Array)(object)t1;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T1>()) {
						IList asList = (IList)t1;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t1);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t2 != null) {
					if (IsArrayNotBuffer<T2>()) {
						Array asArray = (Array)(object)t2;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T2>()) {
						IList asList = (IList)t2;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t2);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t3 != null) {
					if (IsArrayNotBuffer<T3>()) {
						Array asArray = (Array)(object)t3;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T3>()) {
						IList asList = (IList)t3;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t3);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				State.Call(argN, LuauState.LUA_MULTRET);
				int returnCount = State.GetTop() - oldTop;

				TReturn? retval;
				if (ValueTupleAccessor.IsValueTupleType(typeof(TReturn))) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
				} else if (typeof(TReturn).IsArray) {
					Array result = Array.CreateInstanceFromArrayType(typeof(TReturn), returnCount);
					State.TryToManyObjectsArray(-returnCount, ref result, allowUnsafePartialCommit: true);
					retval = (TReturn)(object)result;
				// No ImmutableArray here. No way to do it nongenerically, want to avoid reflection
				} else {
					State.TryToObject(-1, out retval);
				}
				return retval;
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Invokes this function using the provided parameter types.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public void Call<T1, T2, T3>(T1? t1, T2? t2, T3? t3) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				PushToStack();
				int argN = 0;
				if (t1 != null) {
					if (IsArrayNotBuffer<T1>()) {
						Array asArray = (Array)(object)t1;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T1>()) {
						IList asList = (IList)t1;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t1);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t2 != null) {
					if (IsArrayNotBuffer<T2>()) {
						Array asArray = (Array)(object)t2;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T2>()) {
						IList asList = (IList)t2;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t2);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t3 != null) {
					if (IsArrayNotBuffer<T3>()) {
						Array asArray = (Array)(object)t3;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T3>()) {
						IList asList = (IList)t3;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t3);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				State.Call(argN, 0);
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Invokes this function using the provided parameter types and return type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public TReturn? CallReturning<T1, T2, T3, T4, TReturn>(T1? t1, T2? t2, T3? t3, T4? t4) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				int oldTop = State.GetTop();
				PushToStack();
				int argN = 0;
				if (t1 != null) {
					if (IsArrayNotBuffer<T1>()) {
						Array asArray = (Array)(object)t1;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T1>()) {
						IList asList = (IList)t1;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t1);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t2 != null) {
					if (IsArrayNotBuffer<T2>()) {
						Array asArray = (Array)(object)t2;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T2>()) {
						IList asList = (IList)t2;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t2);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t3 != null) {
					if (IsArrayNotBuffer<T3>()) {
						Array asArray = (Array)(object)t3;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T3>()) {
						IList asList = (IList)t3;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t3);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t4 != null) {
					if (IsArrayNotBuffer<T4>()) {
						Array asArray = (Array)(object)t4;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T4>()) {
						IList asList = (IList)t4;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t4);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				State.Call(argN, LuauState.LUA_MULTRET);
				int returnCount = State.GetTop() - oldTop;

				TReturn? retval;
				if (ValueTupleAccessor.IsValueTupleType(typeof(TReturn))) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
				} else if (typeof(TReturn).IsArray) {
					Array result = Array.CreateInstanceFromArrayType(typeof(TReturn), returnCount);
					State.TryToManyObjectsArray(-returnCount, ref result, allowUnsafePartialCommit: true);
					retval = (TReturn)(object)result;
				// No ImmutableArray here. No way to do it nongenerically, want to avoid reflection
				} else {
					State.TryToObject(-1, out retval);
				}
				return retval;
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Invokes this function using the provided parameter types.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public void Call<T1, T2, T3, T4>(T1? t1, T2? t2, T3? t3, T4? t4) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				PushToStack();
				int argN = 0;
				if (t1 != null) {
					if (IsArrayNotBuffer<T1>()) {
						Array asArray = (Array)(object)t1;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T1>()) {
						IList asList = (IList)t1;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t1);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t2 != null) {
					if (IsArrayNotBuffer<T2>()) {
						Array asArray = (Array)(object)t2;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T2>()) {
						IList asList = (IList)t2;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t2);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t3 != null) {
					if (IsArrayNotBuffer<T3>()) {
						Array asArray = (Array)(object)t3;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T3>()) {
						IList asList = (IList)t3;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t3);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t4 != null) {
					if (IsArrayNotBuffer<T4>()) {
						Array asArray = (Array)(object)t4;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T4>()) {
						IList asList = (IList)t4;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t4);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				State.Call(argN, 0);
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Invokes this function using the provided parameter types and return type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public TReturn? CallReturning<T1, T2, T3, T4, T5, TReturn>(T1? t1, T2? t2, T3? t3, T4? t4, T5? t5) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				int oldTop = State.GetTop();
				PushToStack();
				int argN = 0;
				if (t1 != null) {
					if (IsArrayNotBuffer<T1>()) {
						Array asArray = (Array)(object)t1;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T1>()) {
						IList asList = (IList)t1;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t1);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t2 != null) {
					if (IsArrayNotBuffer<T2>()) {
						Array asArray = (Array)(object)t2;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T2>()) {
						IList asList = (IList)t2;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t2);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t3 != null) {
					if (IsArrayNotBuffer<T3>()) {
						Array asArray = (Array)(object)t3;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T3>()) {
						IList asList = (IList)t3;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t3);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t4 != null) {
					if (IsArrayNotBuffer<T4>()) {
						Array asArray = (Array)(object)t4;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T4>()) {
						IList asList = (IList)t4;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t4);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t5 != null) {
					if (IsArrayNotBuffer<T5>()) {
						Array asArray = (Array)(object)t5;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T5>()) {
						IList asList = (IList)t5;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t5);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				State.Call(argN, LuauState.LUA_MULTRET);
				int returnCount = State.GetTop() - oldTop;

				TReturn? retval;
				if (ValueTupleAccessor.IsValueTupleType(typeof(TReturn))) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
				} else if (typeof(TReturn).IsArray) {
					Array result = Array.CreateInstanceFromArrayType(typeof(TReturn), returnCount);
					State.TryToManyObjectsArray(-returnCount, ref result, allowUnsafePartialCommit: true);
					retval = (TReturn)(object)result;
				// No ImmutableArray here. No way to do it nongenerically, want to avoid reflection
				} else {
					State.TryToObject(-1, out retval);
				}
				return retval;
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Invokes this function using the provided parameter types.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public void Call<T1, T2, T3, T4, T5>(T1? t1, T2? t2, T3? t3, T4? t4, T5? t5) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				PushToStack();
				int argN = 0;
				if (t1 != null) {
					if (IsArrayNotBuffer<T1>()) {
						Array asArray = (Array)(object)t1;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T1>()) {
						IList asList = (IList)t1;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t1);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t2 != null) {
					if (IsArrayNotBuffer<T2>()) {
						Array asArray = (Array)(object)t2;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T2>()) {
						IList asList = (IList)t2;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t2);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t3 != null) {
					if (IsArrayNotBuffer<T3>()) {
						Array asArray = (Array)(object)t3;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T3>()) {
						IList asList = (IList)t3;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t3);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t4 != null) {
					if (IsArrayNotBuffer<T4>()) {
						Array asArray = (Array)(object)t4;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T4>()) {
						IList asList = (IList)t4;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t4);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t5 != null) {
					if (IsArrayNotBuffer<T5>()) {
						Array asArray = (Array)(object)t5;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T5>()) {
						IList asList = (IList)t5;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t5);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				State.Call(argN, 0);
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Invokes this function using the provided parameter types and return type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public TReturn? CallReturning<T1, T2, T3, T4, T5, T6, TReturn>(T1? t1, T2? t2, T3? t3, T4? t4, T5? t5, T6? t6) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				int oldTop = State.GetTop();
				PushToStack();
				int argN = 0;
				if (t1 != null) {
					if (IsArrayNotBuffer<T1>()) {
						Array asArray = (Array)(object)t1;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T1>()) {
						IList asList = (IList)t1;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t1);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t2 != null) {
					if (IsArrayNotBuffer<T2>()) {
						Array asArray = (Array)(object)t2;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T2>()) {
						IList asList = (IList)t2;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t2);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t3 != null) {
					if (IsArrayNotBuffer<T3>()) {
						Array asArray = (Array)(object)t3;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T3>()) {
						IList asList = (IList)t3;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t3);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t4 != null) {
					if (IsArrayNotBuffer<T4>()) {
						Array asArray = (Array)(object)t4;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T4>()) {
						IList asList = (IList)t4;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t4);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t5 != null) {
					if (IsArrayNotBuffer<T5>()) {
						Array asArray = (Array)(object)t5;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T5>()) {
						IList asList = (IList)t5;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t5);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t6 != null) {
					if (IsArrayNotBuffer<T6>()) {
						Array asArray = (Array)(object)t6;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T6>()) {
						IList asList = (IList)t6;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t6);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				State.Call(argN, LuauState.LUA_MULTRET);
				int returnCount = State.GetTop() - oldTop;

				TReturn? retval;
				if (ValueTupleAccessor.IsValueTupleType(typeof(TReturn))) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
				} else if (typeof(TReturn).IsArray) {
					Array result = Array.CreateInstanceFromArrayType(typeof(TReturn), returnCount);
					State.TryToManyObjectsArray(-returnCount, ref result, allowUnsafePartialCommit: true);
					retval = (TReturn)(object)result;
				// No ImmutableArray here. No way to do it nongenerically, want to avoid reflection
				} else {
					State.TryToObject(-1, out retval);
				}
				return retval;
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Invokes this function using the provided parameter types.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public void Call<T1, T2, T3, T4, T5, T6>(T1? t1, T2? t2, T3? t3, T4? t4, T5? t5, T6? t6) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				PushToStack();
				int argN = 0;
				if (t1 != null) {
					if (IsArrayNotBuffer<T1>()) {
						Array asArray = (Array)(object)t1;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T1>()) {
						IList asList = (IList)t1;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t1);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t2 != null) {
					if (IsArrayNotBuffer<T2>()) {
						Array asArray = (Array)(object)t2;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T2>()) {
						IList asList = (IList)t2;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t2);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t3 != null) {
					if (IsArrayNotBuffer<T3>()) {
						Array asArray = (Array)(object)t3;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T3>()) {
						IList asList = (IList)t3;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t3);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t4 != null) {
					if (IsArrayNotBuffer<T4>()) {
						Array asArray = (Array)(object)t4;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T4>()) {
						IList asList = (IList)t4;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t4);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t5 != null) {
					if (IsArrayNotBuffer<T5>()) {
						Array asArray = (Array)(object)t5;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T5>()) {
						IList asList = (IList)t5;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t5);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t6 != null) {
					if (IsArrayNotBuffer<T6>()) {
						Array asArray = (Array)(object)t6;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T6>()) {
						IList asList = (IList)t6;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t6);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				State.Call(argN, 0);
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Invokes this function using the provided parameter types and return type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public TReturn? CallReturning<T1, T2, T3, T4, T5, T6, T7, TReturn>(T1? t1, T2? t2, T3? t3, T4? t4, T5? t5, T6? t6, T7? t7) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				int oldTop = State.GetTop();
				PushToStack();
				int argN = 0;
				if (t1 != null) {
					if (IsArrayNotBuffer<T1>()) {
						Array asArray = (Array)(object)t1;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T1>()) {
						IList asList = (IList)t1;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t1);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t2 != null) {
					if (IsArrayNotBuffer<T2>()) {
						Array asArray = (Array)(object)t2;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T2>()) {
						IList asList = (IList)t2;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t2);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t3 != null) {
					if (IsArrayNotBuffer<T3>()) {
						Array asArray = (Array)(object)t3;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T3>()) {
						IList asList = (IList)t3;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t3);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t4 != null) {
					if (IsArrayNotBuffer<T4>()) {
						Array asArray = (Array)(object)t4;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T4>()) {
						IList asList = (IList)t4;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t4);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t5 != null) {
					if (IsArrayNotBuffer<T5>()) {
						Array asArray = (Array)(object)t5;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T5>()) {
						IList asList = (IList)t5;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t5);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t6 != null) {
					if (IsArrayNotBuffer<T6>()) {
						Array asArray = (Array)(object)t6;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T6>()) {
						IList asList = (IList)t6;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t6);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t7 != null) {
					if (IsArrayNotBuffer<T7>()) {
						Array asArray = (Array)(object)t7;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T7>()) {
						IList asList = (IList)t7;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t7);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				State.Call(argN, LuauState.LUA_MULTRET);
				int returnCount = State.GetTop() - oldTop;

				TReturn? retval;
				if (ValueTupleAccessor.IsValueTupleType(typeof(TReturn))) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
				} else if (typeof(TReturn).IsArray) {
					Array result = Array.CreateInstanceFromArrayType(typeof(TReturn), returnCount);
					State.TryToManyObjectsArray(-returnCount, ref result, allowUnsafePartialCommit: true);
					retval = (TReturn)(object)result;
				// No ImmutableArray here. No way to do it nongenerically, want to avoid reflection
				} else {
					State.TryToObject(-1, out retval);
				}
				return retval;
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Invokes this function using the provided parameter types.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public void Call<T1, T2, T3, T4, T5, T6, T7>(T1? t1, T2? t2, T3? t3, T4? t4, T5? t5, T6? t6, T7? t7) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				PushToStack();
				int argN = 0;
				if (t1 != null) {
					if (IsArrayNotBuffer<T1>()) {
						Array asArray = (Array)(object)t1;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T1>()) {
						IList asList = (IList)t1;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t1);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t2 != null) {
					if (IsArrayNotBuffer<T2>()) {
						Array asArray = (Array)(object)t2;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T2>()) {
						IList asList = (IList)t2;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t2);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t3 != null) {
					if (IsArrayNotBuffer<T3>()) {
						Array asArray = (Array)(object)t3;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T3>()) {
						IList asList = (IList)t3;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t3);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t4 != null) {
					if (IsArrayNotBuffer<T4>()) {
						Array asArray = (Array)(object)t4;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T4>()) {
						IList asList = (IList)t4;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t4);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t5 != null) {
					if (IsArrayNotBuffer<T5>()) {
						Array asArray = (Array)(object)t5;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T5>()) {
						IList asList = (IList)t5;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t5);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t6 != null) {
					if (IsArrayNotBuffer<T6>()) {
						Array asArray = (Array)(object)t6;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T6>()) {
						IList asList = (IList)t6;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t6);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t7 != null) {
					if (IsArrayNotBuffer<T7>()) {
						Array asArray = (Array)(object)t7;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T7>()) {
						IList asList = (IList)t7;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t7);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				State.Call(argN, 0);
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Invokes this function using the provided parameter types and return type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public TReturn? CallReturning<T1, T2, T3, T4, T5, T6, T7, T8, TReturn>(T1? t1, T2? t2, T3? t3, T4? t4, T5? t5, T6? t6, T7? t7, T8? t8) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				int oldTop = State.GetTop();
				PushToStack();
				int argN = 0;
				if (t1 != null) {
					if (IsArrayNotBuffer<T1>()) {
						Array asArray = (Array)(object)t1;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T1>()) {
						IList asList = (IList)t1;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t1);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t2 != null) {
					if (IsArrayNotBuffer<T2>()) {
						Array asArray = (Array)(object)t2;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T2>()) {
						IList asList = (IList)t2;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t2);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t3 != null) {
					if (IsArrayNotBuffer<T3>()) {
						Array asArray = (Array)(object)t3;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T3>()) {
						IList asList = (IList)t3;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t3);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t4 != null) {
					if (IsArrayNotBuffer<T4>()) {
						Array asArray = (Array)(object)t4;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T4>()) {
						IList asList = (IList)t4;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t4);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t5 != null) {
					if (IsArrayNotBuffer<T5>()) {
						Array asArray = (Array)(object)t5;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T5>()) {
						IList asList = (IList)t5;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t5);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t6 != null) {
					if (IsArrayNotBuffer<T6>()) {
						Array asArray = (Array)(object)t6;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T6>()) {
						IList asList = (IList)t6;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t6);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t7 != null) {
					if (IsArrayNotBuffer<T7>()) {
						Array asArray = (Array)(object)t7;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T7>()) {
						IList asList = (IList)t7;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t7);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t8 != null) {
					if (IsArrayNotBuffer<T8>()) {
						Array asArray = (Array)(object)t8;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T8>()) {
						IList asList = (IList)t8;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t8);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				State.Call(argN, LuauState.LUA_MULTRET);
				int returnCount = State.GetTop() - oldTop;

				TReturn? retval;
				if (ValueTupleAccessor.IsValueTupleType(typeof(TReturn))) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
				} else if (typeof(TReturn).IsArray) {
					Array result = Array.CreateInstanceFromArrayType(typeof(TReturn), returnCount);
					State.TryToManyObjectsArray(-returnCount, ref result, allowUnsafePartialCommit: true);
					retval = (TReturn)(object)result;
				// No ImmutableArray here. No way to do it nongenerically, want to avoid reflection
				} else {
					State.TryToObject(-1, out retval);
				}
				return retval;
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Invokes this function using the provided parameter types.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public void Call<T1, T2, T3, T4, T5, T6, T7, T8>(T1? t1, T2? t2, T3? t3, T4? t4, T5? t5, T6? t6, T7? t7, T8? t8) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				PushToStack();
				int argN = 0;
				if (t1 != null) {
					if (IsArrayNotBuffer<T1>()) {
						Array asArray = (Array)(object)t1;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T1>()) {
						IList asList = (IList)t1;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t1);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t2 != null) {
					if (IsArrayNotBuffer<T2>()) {
						Array asArray = (Array)(object)t2;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T2>()) {
						IList asList = (IList)t2;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t2);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t3 != null) {
					if (IsArrayNotBuffer<T3>()) {
						Array asArray = (Array)(object)t3;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T3>()) {
						IList asList = (IList)t3;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t3);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t4 != null) {
					if (IsArrayNotBuffer<T4>()) {
						Array asArray = (Array)(object)t4;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T4>()) {
						IList asList = (IList)t4;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t4);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t5 != null) {
					if (IsArrayNotBuffer<T5>()) {
						Array asArray = (Array)(object)t5;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T5>()) {
						IList asList = (IList)t5;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t5);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t6 != null) {
					if (IsArrayNotBuffer<T6>()) {
						Array asArray = (Array)(object)t6;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T6>()) {
						IList asList = (IList)t6;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t6);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t7 != null) {
					if (IsArrayNotBuffer<T7>()) {
						Array asArray = (Array)(object)t7;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T7>()) {
						IList asList = (IList)t7;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t7);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t8 != null) {
					if (IsArrayNotBuffer<T8>()) {
						Array asArray = (Array)(object)t8;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T8>()) {
						IList asList = (IList)t8;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t8);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				State.Call(argN, 0);
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Invokes this function using the provided parameter types and return type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public TReturn? CallReturning<T1, T2, T3, T4, T5, T6, T7, T8, T9, TReturn>(T1? t1, T2? t2, T3? t3, T4? t4, T5? t5, T6? t6, T7? t7, T8? t8, T9? t9) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				int oldTop = State.GetTop();
				PushToStack();
				int argN = 0;
				if (t1 != null) {
					if (IsArrayNotBuffer<T1>()) {
						Array asArray = (Array)(object)t1;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T1>()) {
						IList asList = (IList)t1;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t1);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t2 != null) {
					if (IsArrayNotBuffer<T2>()) {
						Array asArray = (Array)(object)t2;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T2>()) {
						IList asList = (IList)t2;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t2);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t3 != null) {
					if (IsArrayNotBuffer<T3>()) {
						Array asArray = (Array)(object)t3;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T3>()) {
						IList asList = (IList)t3;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t3);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t4 != null) {
					if (IsArrayNotBuffer<T4>()) {
						Array asArray = (Array)(object)t4;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T4>()) {
						IList asList = (IList)t4;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t4);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t5 != null) {
					if (IsArrayNotBuffer<T5>()) {
						Array asArray = (Array)(object)t5;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T5>()) {
						IList asList = (IList)t5;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t5);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t6 != null) {
					if (IsArrayNotBuffer<T6>()) {
						Array asArray = (Array)(object)t6;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T6>()) {
						IList asList = (IList)t6;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t6);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t7 != null) {
					if (IsArrayNotBuffer<T7>()) {
						Array asArray = (Array)(object)t7;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T7>()) {
						IList asList = (IList)t7;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t7);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t8 != null) {
					if (IsArrayNotBuffer<T8>()) {
						Array asArray = (Array)(object)t8;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T8>()) {
						IList asList = (IList)t8;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t8);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t9 != null) {
					if (IsArrayNotBuffer<T9>()) {
						Array asArray = (Array)(object)t9;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T9>()) {
						IList asList = (IList)t9;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t9);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				State.Call(argN, LuauState.LUA_MULTRET);
				int returnCount = State.GetTop() - oldTop;

				TReturn? retval;
				if (ValueTupleAccessor.IsValueTupleType(typeof(TReturn))) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
				} else if (typeof(TReturn).IsArray) {
					Array result = Array.CreateInstanceFromArrayType(typeof(TReturn), returnCount);
					State.TryToManyObjectsArray(-returnCount, ref result, allowUnsafePartialCommit: true);
					retval = (TReturn)(object)result;
				// No ImmutableArray here. No way to do it nongenerically, want to avoid reflection
				} else {
					State.TryToObject(-1, out retval);
				}
				return retval;
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Invokes this function using the provided parameter types.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public void Call<T1, T2, T3, T4, T5, T6, T7, T8, T9>(T1? t1, T2? t2, T3? t3, T4? t4, T5? t5, T6? t6, T7? t7, T8? t8, T9? t9) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				PushToStack();
				int argN = 0;
				if (t1 != null) {
					if (IsArrayNotBuffer<T1>()) {
						Array asArray = (Array)(object)t1;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T1>()) {
						IList asList = (IList)t1;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t1);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t2 != null) {
					if (IsArrayNotBuffer<T2>()) {
						Array asArray = (Array)(object)t2;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T2>()) {
						IList asList = (IList)t2;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t2);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t3 != null) {
					if (IsArrayNotBuffer<T3>()) {
						Array asArray = (Array)(object)t3;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T3>()) {
						IList asList = (IList)t3;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t3);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t4 != null) {
					if (IsArrayNotBuffer<T4>()) {
						Array asArray = (Array)(object)t4;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T4>()) {
						IList asList = (IList)t4;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t4);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t5 != null) {
					if (IsArrayNotBuffer<T5>()) {
						Array asArray = (Array)(object)t5;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T5>()) {
						IList asList = (IList)t5;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t5);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t6 != null) {
					if (IsArrayNotBuffer<T6>()) {
						Array asArray = (Array)(object)t6;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T6>()) {
						IList asList = (IList)t6;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t6);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t7 != null) {
					if (IsArrayNotBuffer<T7>()) {
						Array asArray = (Array)(object)t7;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T7>()) {
						IList asList = (IList)t7;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t7);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t8 != null) {
					if (IsArrayNotBuffer<T8>()) {
						Array asArray = (Array)(object)t8;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T8>()) {
						IList asList = (IList)t8;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t8);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t9 != null) {
					if (IsArrayNotBuffer<T9>()) {
						Array asArray = (Array)(object)t9;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T9>()) {
						IList asList = (IList)t9;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t9);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				State.Call(argN, 0);
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Invokes this function using the provided parameter types and return type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public TReturn? CallReturning<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, TReturn>(T1? t1, T2? t2, T3? t3, T4? t4, T5? t5, T6? t6, T7? t7, T8? t8, T9? t9, T10? t10) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				int oldTop = State.GetTop();
				PushToStack();
				int argN = 0;
				if (t1 != null) {
					if (IsArrayNotBuffer<T1>()) {
						Array asArray = (Array)(object)t1;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T1>()) {
						IList asList = (IList)t1;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t1);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t2 != null) {
					if (IsArrayNotBuffer<T2>()) {
						Array asArray = (Array)(object)t2;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T2>()) {
						IList asList = (IList)t2;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t2);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t3 != null) {
					if (IsArrayNotBuffer<T3>()) {
						Array asArray = (Array)(object)t3;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T3>()) {
						IList asList = (IList)t3;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t3);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t4 != null) {
					if (IsArrayNotBuffer<T4>()) {
						Array asArray = (Array)(object)t4;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T4>()) {
						IList asList = (IList)t4;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t4);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t5 != null) {
					if (IsArrayNotBuffer<T5>()) {
						Array asArray = (Array)(object)t5;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T5>()) {
						IList asList = (IList)t5;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t5);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t6 != null) {
					if (IsArrayNotBuffer<T6>()) {
						Array asArray = (Array)(object)t6;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T6>()) {
						IList asList = (IList)t6;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t6);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t7 != null) {
					if (IsArrayNotBuffer<T7>()) {
						Array asArray = (Array)(object)t7;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T7>()) {
						IList asList = (IList)t7;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t7);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t8 != null) {
					if (IsArrayNotBuffer<T8>()) {
						Array asArray = (Array)(object)t8;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T8>()) {
						IList asList = (IList)t8;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t8);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t9 != null) {
					if (IsArrayNotBuffer<T9>()) {
						Array asArray = (Array)(object)t9;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T9>()) {
						IList asList = (IList)t9;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t9);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t10 != null) {
					if (IsArrayNotBuffer<T10>()) {
						Array asArray = (Array)(object)t10;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T10>()) {
						IList asList = (IList)t10;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t10);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				State.Call(argN, LuauState.LUA_MULTRET);
				int returnCount = State.GetTop() - oldTop;

				TReturn? retval;
				if (ValueTupleAccessor.IsValueTupleType(typeof(TReturn))) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
				} else if (typeof(TReturn).IsArray) {
					Array result = Array.CreateInstanceFromArrayType(typeof(TReturn), returnCount);
					State.TryToManyObjectsArray(-returnCount, ref result, allowUnsafePartialCommit: true);
					retval = (TReturn)(object)result;
				// No ImmutableArray here. No way to do it nongenerically, want to avoid reflection
				} else {
					State.TryToObject(-1, out retval);
				}
				return retval;
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Invokes this function using the provided parameter types.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public void Call<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>(T1? t1, T2? t2, T3? t3, T4? t4, T5? t5, T6? t6, T7? t7, T8? t8, T9? t9, T10? t10) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				PushToStack();
				int argN = 0;
				if (t1 != null) {
					if (IsArrayNotBuffer<T1>()) {
						Array asArray = (Array)(object)t1;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T1>()) {
						IList asList = (IList)t1;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t1);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t2 != null) {
					if (IsArrayNotBuffer<T2>()) {
						Array asArray = (Array)(object)t2;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T2>()) {
						IList asList = (IList)t2;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t2);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t3 != null) {
					if (IsArrayNotBuffer<T3>()) {
						Array asArray = (Array)(object)t3;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T3>()) {
						IList asList = (IList)t3;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t3);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t4 != null) {
					if (IsArrayNotBuffer<T4>()) {
						Array asArray = (Array)(object)t4;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T4>()) {
						IList asList = (IList)t4;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t4);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t5 != null) {
					if (IsArrayNotBuffer<T5>()) {
						Array asArray = (Array)(object)t5;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T5>()) {
						IList asList = (IList)t5;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t5);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t6 != null) {
					if (IsArrayNotBuffer<T6>()) {
						Array asArray = (Array)(object)t6;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T6>()) {
						IList asList = (IList)t6;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t6);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t7 != null) {
					if (IsArrayNotBuffer<T7>()) {
						Array asArray = (Array)(object)t7;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T7>()) {
						IList asList = (IList)t7;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t7);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t8 != null) {
					if (IsArrayNotBuffer<T8>()) {
						Array asArray = (Array)(object)t8;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T8>()) {
						IList asList = (IList)t8;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t8);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t9 != null) {
					if (IsArrayNotBuffer<T9>()) {
						Array asArray = (Array)(object)t9;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T9>()) {
						IList asList = (IList)t9;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t9);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t10 != null) {
					if (IsArrayNotBuffer<T10>()) {
						Array asArray = (Array)(object)t10;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T10>()) {
						IList asList = (IList)t10;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t10);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				State.Call(argN, 0);
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Invokes this function using the provided parameter types and return type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public TReturn? CallReturning<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, TReturn>(T1? t1, T2? t2, T3? t3, T4? t4, T5? t5, T6? t6, T7? t7, T8? t8, T9? t9, T10? t10, T11? t11) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				int oldTop = State.GetTop();
				PushToStack();
				int argN = 0;
				if (t1 != null) {
					if (IsArrayNotBuffer<T1>()) {
						Array asArray = (Array)(object)t1;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T1>()) {
						IList asList = (IList)t1;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t1);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t2 != null) {
					if (IsArrayNotBuffer<T2>()) {
						Array asArray = (Array)(object)t2;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T2>()) {
						IList asList = (IList)t2;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t2);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t3 != null) {
					if (IsArrayNotBuffer<T3>()) {
						Array asArray = (Array)(object)t3;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T3>()) {
						IList asList = (IList)t3;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t3);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t4 != null) {
					if (IsArrayNotBuffer<T4>()) {
						Array asArray = (Array)(object)t4;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T4>()) {
						IList asList = (IList)t4;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t4);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t5 != null) {
					if (IsArrayNotBuffer<T5>()) {
						Array asArray = (Array)(object)t5;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T5>()) {
						IList asList = (IList)t5;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t5);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t6 != null) {
					if (IsArrayNotBuffer<T6>()) {
						Array asArray = (Array)(object)t6;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T6>()) {
						IList asList = (IList)t6;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t6);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t7 != null) {
					if (IsArrayNotBuffer<T7>()) {
						Array asArray = (Array)(object)t7;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T7>()) {
						IList asList = (IList)t7;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t7);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t8 != null) {
					if (IsArrayNotBuffer<T8>()) {
						Array asArray = (Array)(object)t8;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T8>()) {
						IList asList = (IList)t8;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t8);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t9 != null) {
					if (IsArrayNotBuffer<T9>()) {
						Array asArray = (Array)(object)t9;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T9>()) {
						IList asList = (IList)t9;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t9);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t10 != null) {
					if (IsArrayNotBuffer<T10>()) {
						Array asArray = (Array)(object)t10;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T10>()) {
						IList asList = (IList)t10;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t10);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t11 != null) {
					if (IsArrayNotBuffer<T11>()) {
						Array asArray = (Array)(object)t11;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T11>()) {
						IList asList = (IList)t11;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t11);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				State.Call(argN, LuauState.LUA_MULTRET);
				int returnCount = State.GetTop() - oldTop;

				TReturn? retval;
				if (ValueTupleAccessor.IsValueTupleType(typeof(TReturn))) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
				} else if (typeof(TReturn).IsArray) {
					Array result = Array.CreateInstanceFromArrayType(typeof(TReturn), returnCount);
					State.TryToManyObjectsArray(-returnCount, ref result, allowUnsafePartialCommit: true);
					retval = (TReturn)(object)result;
				// No ImmutableArray here. No way to do it nongenerically, want to avoid reflection
				} else {
					State.TryToObject(-1, out retval);
				}
				return retval;
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Invokes this function using the provided parameter types.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public void Call<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>(T1? t1, T2? t2, T3? t3, T4? t4, T5? t5, T6? t6, T7? t7, T8? t8, T9? t9, T10? t10, T11? t11) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				PushToStack();
				int argN = 0;
				if (t1 != null) {
					if (IsArrayNotBuffer<T1>()) {
						Array asArray = (Array)(object)t1;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T1>()) {
						IList asList = (IList)t1;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t1);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t2 != null) {
					if (IsArrayNotBuffer<T2>()) {
						Array asArray = (Array)(object)t2;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T2>()) {
						IList asList = (IList)t2;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t2);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t3 != null) {
					if (IsArrayNotBuffer<T3>()) {
						Array asArray = (Array)(object)t3;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T3>()) {
						IList asList = (IList)t3;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t3);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t4 != null) {
					if (IsArrayNotBuffer<T4>()) {
						Array asArray = (Array)(object)t4;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T4>()) {
						IList asList = (IList)t4;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t4);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t5 != null) {
					if (IsArrayNotBuffer<T5>()) {
						Array asArray = (Array)(object)t5;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T5>()) {
						IList asList = (IList)t5;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t5);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t6 != null) {
					if (IsArrayNotBuffer<T6>()) {
						Array asArray = (Array)(object)t6;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T6>()) {
						IList asList = (IList)t6;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t6);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t7 != null) {
					if (IsArrayNotBuffer<T7>()) {
						Array asArray = (Array)(object)t7;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T7>()) {
						IList asList = (IList)t7;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t7);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t8 != null) {
					if (IsArrayNotBuffer<T8>()) {
						Array asArray = (Array)(object)t8;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T8>()) {
						IList asList = (IList)t8;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t8);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t9 != null) {
					if (IsArrayNotBuffer<T9>()) {
						Array asArray = (Array)(object)t9;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T9>()) {
						IList asList = (IList)t9;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t9);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t10 != null) {
					if (IsArrayNotBuffer<T10>()) {
						Array asArray = (Array)(object)t10;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T10>()) {
						IList asList = (IList)t10;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t10);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t11 != null) {
					if (IsArrayNotBuffer<T11>()) {
						Array asArray = (Array)(object)t11;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T11>()) {
						IList asList = (IList)t11;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t11);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				State.Call(argN, 0);
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Invokes this function using the provided parameter types and return type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public TReturn? CallReturning<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, TReturn>(T1? t1, T2? t2, T3? t3, T4? t4, T5? t5, T6? t6, T7? t7, T8? t8, T9? t9, T10? t10, T11? t11, T12? t12) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				int oldTop = State.GetTop();
				PushToStack();
				int argN = 0;
				if (t1 != null) {
					if (IsArrayNotBuffer<T1>()) {
						Array asArray = (Array)(object)t1;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T1>()) {
						IList asList = (IList)t1;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t1);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t2 != null) {
					if (IsArrayNotBuffer<T2>()) {
						Array asArray = (Array)(object)t2;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T2>()) {
						IList asList = (IList)t2;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t2);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t3 != null) {
					if (IsArrayNotBuffer<T3>()) {
						Array asArray = (Array)(object)t3;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T3>()) {
						IList asList = (IList)t3;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t3);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t4 != null) {
					if (IsArrayNotBuffer<T4>()) {
						Array asArray = (Array)(object)t4;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T4>()) {
						IList asList = (IList)t4;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t4);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t5 != null) {
					if (IsArrayNotBuffer<T5>()) {
						Array asArray = (Array)(object)t5;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T5>()) {
						IList asList = (IList)t5;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t5);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t6 != null) {
					if (IsArrayNotBuffer<T6>()) {
						Array asArray = (Array)(object)t6;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T6>()) {
						IList asList = (IList)t6;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t6);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t7 != null) {
					if (IsArrayNotBuffer<T7>()) {
						Array asArray = (Array)(object)t7;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T7>()) {
						IList asList = (IList)t7;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t7);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t8 != null) {
					if (IsArrayNotBuffer<T8>()) {
						Array asArray = (Array)(object)t8;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T8>()) {
						IList asList = (IList)t8;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t8);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t9 != null) {
					if (IsArrayNotBuffer<T9>()) {
						Array asArray = (Array)(object)t9;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T9>()) {
						IList asList = (IList)t9;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t9);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t10 != null) {
					if (IsArrayNotBuffer<T10>()) {
						Array asArray = (Array)(object)t10;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T10>()) {
						IList asList = (IList)t10;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t10);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t11 != null) {
					if (IsArrayNotBuffer<T11>()) {
						Array asArray = (Array)(object)t11;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T11>()) {
						IList asList = (IList)t11;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t11);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t12 != null) {
					if (IsArrayNotBuffer<T12>()) {
						Array asArray = (Array)(object)t12;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T12>()) {
						IList asList = (IList)t12;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t12);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				State.Call(argN, LuauState.LUA_MULTRET);
				int returnCount = State.GetTop() - oldTop;

				TReturn? retval;
				if (ValueTupleAccessor.IsValueTupleType(typeof(TReturn))) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
				} else if (typeof(TReturn).IsArray) {
					Array result = Array.CreateInstanceFromArrayType(typeof(TReturn), returnCount);
					State.TryToManyObjectsArray(-returnCount, ref result, allowUnsafePartialCommit: true);
					retval = (TReturn)(object)result;
				// No ImmutableArray here. No way to do it nongenerically, want to avoid reflection
				} else {
					State.TryToObject(-1, out retval);
				}
				return retval;
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Invokes this function using the provided parameter types.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public void Call<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>(T1? t1, T2? t2, T3? t3, T4? t4, T5? t5, T6? t6, T7? t7, T8? t8, T9? t9, T10? t10, T11? t11, T12? t12) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				PushToStack();
				int argN = 0;
				if (t1 != null) {
					if (IsArrayNotBuffer<T1>()) {
						Array asArray = (Array)(object)t1;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T1>()) {
						IList asList = (IList)t1;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t1);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t2 != null) {
					if (IsArrayNotBuffer<T2>()) {
						Array asArray = (Array)(object)t2;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T2>()) {
						IList asList = (IList)t2;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t2);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t3 != null) {
					if (IsArrayNotBuffer<T3>()) {
						Array asArray = (Array)(object)t3;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T3>()) {
						IList asList = (IList)t3;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t3);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t4 != null) {
					if (IsArrayNotBuffer<T4>()) {
						Array asArray = (Array)(object)t4;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T4>()) {
						IList asList = (IList)t4;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t4);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t5 != null) {
					if (IsArrayNotBuffer<T5>()) {
						Array asArray = (Array)(object)t5;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T5>()) {
						IList asList = (IList)t5;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t5);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t6 != null) {
					if (IsArrayNotBuffer<T6>()) {
						Array asArray = (Array)(object)t6;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T6>()) {
						IList asList = (IList)t6;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t6);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t7 != null) {
					if (IsArrayNotBuffer<T7>()) {
						Array asArray = (Array)(object)t7;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T7>()) {
						IList asList = (IList)t7;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t7);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t8 != null) {
					if (IsArrayNotBuffer<T8>()) {
						Array asArray = (Array)(object)t8;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T8>()) {
						IList asList = (IList)t8;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t8);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t9 != null) {
					if (IsArrayNotBuffer<T9>()) {
						Array asArray = (Array)(object)t9;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T9>()) {
						IList asList = (IList)t9;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t9);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t10 != null) {
					if (IsArrayNotBuffer<T10>()) {
						Array asArray = (Array)(object)t10;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T10>()) {
						IList asList = (IList)t10;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t10);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t11 != null) {
					if (IsArrayNotBuffer<T11>()) {
						Array asArray = (Array)(object)t11;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T11>()) {
						IList asList = (IList)t11;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t11);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t12 != null) {
					if (IsArrayNotBuffer<T12>()) {
						Array asArray = (Array)(object)t12;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T12>()) {
						IList asList = (IList)t12;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t12);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				State.Call(argN, 0);
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Invokes this function using the provided parameter types and return type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public TReturn? CallReturning<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, TReturn>(T1? t1, T2? t2, T3? t3, T4? t4, T5? t5, T6? t6, T7? t7, T8? t8, T9? t9, T10? t10, T11? t11, T12? t12, T13? t13) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				int oldTop = State.GetTop();
				PushToStack();
				int argN = 0;
				if (t1 != null) {
					if (IsArrayNotBuffer<T1>()) {
						Array asArray = (Array)(object)t1;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T1>()) {
						IList asList = (IList)t1;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t1);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t2 != null) {
					if (IsArrayNotBuffer<T2>()) {
						Array asArray = (Array)(object)t2;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T2>()) {
						IList asList = (IList)t2;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t2);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t3 != null) {
					if (IsArrayNotBuffer<T3>()) {
						Array asArray = (Array)(object)t3;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T3>()) {
						IList asList = (IList)t3;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t3);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t4 != null) {
					if (IsArrayNotBuffer<T4>()) {
						Array asArray = (Array)(object)t4;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T4>()) {
						IList asList = (IList)t4;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t4);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t5 != null) {
					if (IsArrayNotBuffer<T5>()) {
						Array asArray = (Array)(object)t5;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T5>()) {
						IList asList = (IList)t5;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t5);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t6 != null) {
					if (IsArrayNotBuffer<T6>()) {
						Array asArray = (Array)(object)t6;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T6>()) {
						IList asList = (IList)t6;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t6);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t7 != null) {
					if (IsArrayNotBuffer<T7>()) {
						Array asArray = (Array)(object)t7;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T7>()) {
						IList asList = (IList)t7;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t7);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t8 != null) {
					if (IsArrayNotBuffer<T8>()) {
						Array asArray = (Array)(object)t8;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T8>()) {
						IList asList = (IList)t8;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t8);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t9 != null) {
					if (IsArrayNotBuffer<T9>()) {
						Array asArray = (Array)(object)t9;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T9>()) {
						IList asList = (IList)t9;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t9);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t10 != null) {
					if (IsArrayNotBuffer<T10>()) {
						Array asArray = (Array)(object)t10;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T10>()) {
						IList asList = (IList)t10;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t10);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t11 != null) {
					if (IsArrayNotBuffer<T11>()) {
						Array asArray = (Array)(object)t11;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T11>()) {
						IList asList = (IList)t11;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t11);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t12 != null) {
					if (IsArrayNotBuffer<T12>()) {
						Array asArray = (Array)(object)t12;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T12>()) {
						IList asList = (IList)t12;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t12);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t13 != null) {
					if (IsArrayNotBuffer<T13>()) {
						Array asArray = (Array)(object)t13;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T13>()) {
						IList asList = (IList)t13;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t13);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				State.Call(argN, LuauState.LUA_MULTRET);
				int returnCount = State.GetTop() - oldTop;

				TReturn? retval;
				if (ValueTupleAccessor.IsValueTupleType(typeof(TReturn))) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
				} else if (typeof(TReturn).IsArray) {
					Array result = Array.CreateInstanceFromArrayType(typeof(TReturn), returnCount);
					State.TryToManyObjectsArray(-returnCount, ref result, allowUnsafePartialCommit: true);
					retval = (TReturn)(object)result;
				// No ImmutableArray here. No way to do it nongenerically, want to avoid reflection
				} else {
					State.TryToObject(-1, out retval);
				}
				return retval;
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Invokes this function using the provided parameter types.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public void Call<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>(T1? t1, T2? t2, T3? t3, T4? t4, T5? t5, T6? t6, T7? t7, T8? t8, T9? t9, T10? t10, T11? t11, T12? t12, T13? t13) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				PushToStack();
				int argN = 0;
				if (t1 != null) {
					if (IsArrayNotBuffer<T1>()) {
						Array asArray = (Array)(object)t1;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T1>()) {
						IList asList = (IList)t1;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t1);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t2 != null) {
					if (IsArrayNotBuffer<T2>()) {
						Array asArray = (Array)(object)t2;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T2>()) {
						IList asList = (IList)t2;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t2);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t3 != null) {
					if (IsArrayNotBuffer<T3>()) {
						Array asArray = (Array)(object)t3;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T3>()) {
						IList asList = (IList)t3;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t3);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t4 != null) {
					if (IsArrayNotBuffer<T4>()) {
						Array asArray = (Array)(object)t4;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T4>()) {
						IList asList = (IList)t4;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t4);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t5 != null) {
					if (IsArrayNotBuffer<T5>()) {
						Array asArray = (Array)(object)t5;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T5>()) {
						IList asList = (IList)t5;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t5);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t6 != null) {
					if (IsArrayNotBuffer<T6>()) {
						Array asArray = (Array)(object)t6;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T6>()) {
						IList asList = (IList)t6;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t6);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t7 != null) {
					if (IsArrayNotBuffer<T7>()) {
						Array asArray = (Array)(object)t7;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T7>()) {
						IList asList = (IList)t7;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t7);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t8 != null) {
					if (IsArrayNotBuffer<T8>()) {
						Array asArray = (Array)(object)t8;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T8>()) {
						IList asList = (IList)t8;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t8);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t9 != null) {
					if (IsArrayNotBuffer<T9>()) {
						Array asArray = (Array)(object)t9;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T9>()) {
						IList asList = (IList)t9;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t9);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t10 != null) {
					if (IsArrayNotBuffer<T10>()) {
						Array asArray = (Array)(object)t10;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T10>()) {
						IList asList = (IList)t10;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t10);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t11 != null) {
					if (IsArrayNotBuffer<T11>()) {
						Array asArray = (Array)(object)t11;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T11>()) {
						IList asList = (IList)t11;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t11);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t12 != null) {
					if (IsArrayNotBuffer<T12>()) {
						Array asArray = (Array)(object)t12;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T12>()) {
						IList asList = (IList)t12;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t12);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t13 != null) {
					if (IsArrayNotBuffer<T13>()) {
						Array asArray = (Array)(object)t13;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T13>()) {
						IList asList = (IList)t13;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t13);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				State.Call(argN, 0);
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Invokes this function using the provided parameter types and return type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public TReturn? CallReturning<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, TReturn>(T1? t1, T2? t2, T3? t3, T4? t4, T5? t5, T6? t6, T7? t7, T8? t8, T9? t9, T10? t10, T11? t11, T12? t12, T13? t13, T14? t14) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				int oldTop = State.GetTop();
				PushToStack();
				int argN = 0;
				if (t1 != null) {
					if (IsArrayNotBuffer<T1>()) {
						Array asArray = (Array)(object)t1;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T1>()) {
						IList asList = (IList)t1;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t1);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t2 != null) {
					if (IsArrayNotBuffer<T2>()) {
						Array asArray = (Array)(object)t2;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T2>()) {
						IList asList = (IList)t2;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t2);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t3 != null) {
					if (IsArrayNotBuffer<T3>()) {
						Array asArray = (Array)(object)t3;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T3>()) {
						IList asList = (IList)t3;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t3);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t4 != null) {
					if (IsArrayNotBuffer<T4>()) {
						Array asArray = (Array)(object)t4;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T4>()) {
						IList asList = (IList)t4;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t4);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t5 != null) {
					if (IsArrayNotBuffer<T5>()) {
						Array asArray = (Array)(object)t5;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T5>()) {
						IList asList = (IList)t5;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t5);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t6 != null) {
					if (IsArrayNotBuffer<T6>()) {
						Array asArray = (Array)(object)t6;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T6>()) {
						IList asList = (IList)t6;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t6);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t7 != null) {
					if (IsArrayNotBuffer<T7>()) {
						Array asArray = (Array)(object)t7;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T7>()) {
						IList asList = (IList)t7;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t7);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t8 != null) {
					if (IsArrayNotBuffer<T8>()) {
						Array asArray = (Array)(object)t8;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T8>()) {
						IList asList = (IList)t8;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t8);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t9 != null) {
					if (IsArrayNotBuffer<T9>()) {
						Array asArray = (Array)(object)t9;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T9>()) {
						IList asList = (IList)t9;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t9);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t10 != null) {
					if (IsArrayNotBuffer<T10>()) {
						Array asArray = (Array)(object)t10;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T10>()) {
						IList asList = (IList)t10;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t10);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t11 != null) {
					if (IsArrayNotBuffer<T11>()) {
						Array asArray = (Array)(object)t11;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T11>()) {
						IList asList = (IList)t11;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t11);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t12 != null) {
					if (IsArrayNotBuffer<T12>()) {
						Array asArray = (Array)(object)t12;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T12>()) {
						IList asList = (IList)t12;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t12);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t13 != null) {
					if (IsArrayNotBuffer<T13>()) {
						Array asArray = (Array)(object)t13;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T13>()) {
						IList asList = (IList)t13;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t13);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t14 != null) {
					if (IsArrayNotBuffer<T14>()) {
						Array asArray = (Array)(object)t14;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T14>()) {
						IList asList = (IList)t14;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t14);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				State.Call(argN, LuauState.LUA_MULTRET);
				int returnCount = State.GetTop() - oldTop;

				TReturn? retval;
				if (ValueTupleAccessor.IsValueTupleType(typeof(TReturn))) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
				} else if (typeof(TReturn).IsArray) {
					Array result = Array.CreateInstanceFromArrayType(typeof(TReturn), returnCount);
					State.TryToManyObjectsArray(-returnCount, ref result, allowUnsafePartialCommit: true);
					retval = (TReturn)(object)result;
				// No ImmutableArray here. No way to do it nongenerically, want to avoid reflection
				} else {
					State.TryToObject(-1, out retval);
				}
				return retval;
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Invokes this function using the provided parameter types.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public void Call<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>(T1? t1, T2? t2, T3? t3, T4? t4, T5? t5, T6? t6, T7? t7, T8? t8, T9? t9, T10? t10, T11? t11, T12? t12, T13? t13, T14? t14) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				PushToStack();
				int argN = 0;
				if (t1 != null) {
					if (IsArrayNotBuffer<T1>()) {
						Array asArray = (Array)(object)t1;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T1>()) {
						IList asList = (IList)t1;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t1);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t2 != null) {
					if (IsArrayNotBuffer<T2>()) {
						Array asArray = (Array)(object)t2;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T2>()) {
						IList asList = (IList)t2;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t2);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t3 != null) {
					if (IsArrayNotBuffer<T3>()) {
						Array asArray = (Array)(object)t3;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T3>()) {
						IList asList = (IList)t3;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t3);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t4 != null) {
					if (IsArrayNotBuffer<T4>()) {
						Array asArray = (Array)(object)t4;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T4>()) {
						IList asList = (IList)t4;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t4);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t5 != null) {
					if (IsArrayNotBuffer<T5>()) {
						Array asArray = (Array)(object)t5;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T5>()) {
						IList asList = (IList)t5;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t5);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t6 != null) {
					if (IsArrayNotBuffer<T6>()) {
						Array asArray = (Array)(object)t6;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T6>()) {
						IList asList = (IList)t6;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t6);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t7 != null) {
					if (IsArrayNotBuffer<T7>()) {
						Array asArray = (Array)(object)t7;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T7>()) {
						IList asList = (IList)t7;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t7);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t8 != null) {
					if (IsArrayNotBuffer<T8>()) {
						Array asArray = (Array)(object)t8;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T8>()) {
						IList asList = (IList)t8;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t8);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t9 != null) {
					if (IsArrayNotBuffer<T9>()) {
						Array asArray = (Array)(object)t9;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T9>()) {
						IList asList = (IList)t9;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t9);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t10 != null) {
					if (IsArrayNotBuffer<T10>()) {
						Array asArray = (Array)(object)t10;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T10>()) {
						IList asList = (IList)t10;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t10);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t11 != null) {
					if (IsArrayNotBuffer<T11>()) {
						Array asArray = (Array)(object)t11;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T11>()) {
						IList asList = (IList)t11;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t11);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t12 != null) {
					if (IsArrayNotBuffer<T12>()) {
						Array asArray = (Array)(object)t12;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T12>()) {
						IList asList = (IList)t12;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t12);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t13 != null) {
					if (IsArrayNotBuffer<T13>()) {
						Array asArray = (Array)(object)t13;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T13>()) {
						IList asList = (IList)t13;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t13);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t14 != null) {
					if (IsArrayNotBuffer<T14>()) {
						Array asArray = (Array)(object)t14;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T14>()) {
						IList asList = (IList)t14;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t14);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				State.Call(argN, 0);
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Invokes this function using the provided parameter types and return type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public TReturn? CallReturning<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, TReturn>(T1? t1, T2? t2, T3? t3, T4? t4, T5? t5, T6? t6, T7? t7, T8? t8, T9? t9, T10? t10, T11? t11, T12? t12, T13? t13, T14? t14, T15? t15) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				int oldTop = State.GetTop();
				PushToStack();
				int argN = 0;
				if (t1 != null) {
					if (IsArrayNotBuffer<T1>()) {
						Array asArray = (Array)(object)t1;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T1>()) {
						IList asList = (IList)t1;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t1);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t2 != null) {
					if (IsArrayNotBuffer<T2>()) {
						Array asArray = (Array)(object)t2;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T2>()) {
						IList asList = (IList)t2;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t2);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t3 != null) {
					if (IsArrayNotBuffer<T3>()) {
						Array asArray = (Array)(object)t3;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T3>()) {
						IList asList = (IList)t3;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t3);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t4 != null) {
					if (IsArrayNotBuffer<T4>()) {
						Array asArray = (Array)(object)t4;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T4>()) {
						IList asList = (IList)t4;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t4);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t5 != null) {
					if (IsArrayNotBuffer<T5>()) {
						Array asArray = (Array)(object)t5;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T5>()) {
						IList asList = (IList)t5;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t5);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t6 != null) {
					if (IsArrayNotBuffer<T6>()) {
						Array asArray = (Array)(object)t6;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T6>()) {
						IList asList = (IList)t6;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t6);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t7 != null) {
					if (IsArrayNotBuffer<T7>()) {
						Array asArray = (Array)(object)t7;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T7>()) {
						IList asList = (IList)t7;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t7);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t8 != null) {
					if (IsArrayNotBuffer<T8>()) {
						Array asArray = (Array)(object)t8;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T8>()) {
						IList asList = (IList)t8;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t8);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t9 != null) {
					if (IsArrayNotBuffer<T9>()) {
						Array asArray = (Array)(object)t9;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T9>()) {
						IList asList = (IList)t9;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t9);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t10 != null) {
					if (IsArrayNotBuffer<T10>()) {
						Array asArray = (Array)(object)t10;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T10>()) {
						IList asList = (IList)t10;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t10);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t11 != null) {
					if (IsArrayNotBuffer<T11>()) {
						Array asArray = (Array)(object)t11;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T11>()) {
						IList asList = (IList)t11;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t11);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t12 != null) {
					if (IsArrayNotBuffer<T12>()) {
						Array asArray = (Array)(object)t12;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T12>()) {
						IList asList = (IList)t12;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t12);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t13 != null) {
					if (IsArrayNotBuffer<T13>()) {
						Array asArray = (Array)(object)t13;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T13>()) {
						IList asList = (IList)t13;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t13);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t14 != null) {
					if (IsArrayNotBuffer<T14>()) {
						Array asArray = (Array)(object)t14;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T14>()) {
						IList asList = (IList)t14;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t14);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t15 != null) {
					if (IsArrayNotBuffer<T15>()) {
						Array asArray = (Array)(object)t15;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T15>()) {
						IList asList = (IList)t15;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t15);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				State.Call(argN, LuauState.LUA_MULTRET);
				int returnCount = State.GetTop() - oldTop;

				TReturn? retval;
				if (ValueTupleAccessor.IsValueTupleType(typeof(TReturn))) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
				} else if (typeof(TReturn).IsArray) {
					Array result = Array.CreateInstanceFromArrayType(typeof(TReturn), returnCount);
					State.TryToManyObjectsArray(-returnCount, ref result, allowUnsafePartialCommit: true);
					retval = (TReturn)(object)result;
				// No ImmutableArray here. No way to do it nongenerically, want to avoid reflection
				} else {
					State.TryToObject(-1, out retval);
				}
				return retval;
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Invokes this function using the provided parameter types.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public void Call<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>(T1? t1, T2? t2, T3? t3, T4? t4, T5? t5, T6? t6, T7? t7, T8? t8, T9? t9, T10? t10, T11? t11, T12? t12, T13? t13, T14? t14, T15? t15) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				PushToStack();
				int argN = 0;
				if (t1 != null) {
					if (IsArrayNotBuffer<T1>()) {
						Array asArray = (Array)(object)t1;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T1>()) {
						IList asList = (IList)t1;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t1);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t2 != null) {
					if (IsArrayNotBuffer<T2>()) {
						Array asArray = (Array)(object)t2;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T2>()) {
						IList asList = (IList)t2;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t2);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t3 != null) {
					if (IsArrayNotBuffer<T3>()) {
						Array asArray = (Array)(object)t3;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T3>()) {
						IList asList = (IList)t3;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t3);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t4 != null) {
					if (IsArrayNotBuffer<T4>()) {
						Array asArray = (Array)(object)t4;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T4>()) {
						IList asList = (IList)t4;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t4);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t5 != null) {
					if (IsArrayNotBuffer<T5>()) {
						Array asArray = (Array)(object)t5;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T5>()) {
						IList asList = (IList)t5;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t5);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t6 != null) {
					if (IsArrayNotBuffer<T6>()) {
						Array asArray = (Array)(object)t6;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T6>()) {
						IList asList = (IList)t6;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t6);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t7 != null) {
					if (IsArrayNotBuffer<T7>()) {
						Array asArray = (Array)(object)t7;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T7>()) {
						IList asList = (IList)t7;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t7);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t8 != null) {
					if (IsArrayNotBuffer<T8>()) {
						Array asArray = (Array)(object)t8;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T8>()) {
						IList asList = (IList)t8;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t8);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t9 != null) {
					if (IsArrayNotBuffer<T9>()) {
						Array asArray = (Array)(object)t9;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T9>()) {
						IList asList = (IList)t9;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t9);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t10 != null) {
					if (IsArrayNotBuffer<T10>()) {
						Array asArray = (Array)(object)t10;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T10>()) {
						IList asList = (IList)t10;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t10);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t11 != null) {
					if (IsArrayNotBuffer<T11>()) {
						Array asArray = (Array)(object)t11;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T11>()) {
						IList asList = (IList)t11;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t11);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t12 != null) {
					if (IsArrayNotBuffer<T12>()) {
						Array asArray = (Array)(object)t12;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T12>()) {
						IList asList = (IList)t12;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t12);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t13 != null) {
					if (IsArrayNotBuffer<T13>()) {
						Array asArray = (Array)(object)t13;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T13>()) {
						IList asList = (IList)t13;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t13);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t14 != null) {
					if (IsArrayNotBuffer<T14>()) {
						Array asArray = (Array)(object)t14;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T14>()) {
						IList asList = (IList)t14;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t14);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t15 != null) {
					if (IsArrayNotBuffer<T15>()) {
						Array asArray = (Array)(object)t15;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T15>()) {
						IList asList = (IList)t15;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t15);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				State.Call(argN, 0);
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Invokes this function using the provided parameter types and return type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public TReturn? CallReturning<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, TReturn>(T1? t1, T2? t2, T3? t3, T4? t4, T5? t5, T6? t6, T7? t7, T8? t8, T9? t9, T10? t10, T11? t11, T12? t12, T13? t13, T14? t14, T15? t15, T16? t16) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				int oldTop = State.GetTop();
				PushToStack();
				int argN = 0;
				if (t1 != null) {
					if (IsArrayNotBuffer<T1>()) {
						Array asArray = (Array)(object)t1;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T1>()) {
						IList asList = (IList)t1;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t1);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t2 != null) {
					if (IsArrayNotBuffer<T2>()) {
						Array asArray = (Array)(object)t2;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T2>()) {
						IList asList = (IList)t2;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t2);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t3 != null) {
					if (IsArrayNotBuffer<T3>()) {
						Array asArray = (Array)(object)t3;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T3>()) {
						IList asList = (IList)t3;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t3);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t4 != null) {
					if (IsArrayNotBuffer<T4>()) {
						Array asArray = (Array)(object)t4;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T4>()) {
						IList asList = (IList)t4;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t4);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t5 != null) {
					if (IsArrayNotBuffer<T5>()) {
						Array asArray = (Array)(object)t5;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T5>()) {
						IList asList = (IList)t5;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t5);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t6 != null) {
					if (IsArrayNotBuffer<T6>()) {
						Array asArray = (Array)(object)t6;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T6>()) {
						IList asList = (IList)t6;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t6);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t7 != null) {
					if (IsArrayNotBuffer<T7>()) {
						Array asArray = (Array)(object)t7;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T7>()) {
						IList asList = (IList)t7;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t7);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t8 != null) {
					if (IsArrayNotBuffer<T8>()) {
						Array asArray = (Array)(object)t8;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T8>()) {
						IList asList = (IList)t8;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t8);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t9 != null) {
					if (IsArrayNotBuffer<T9>()) {
						Array asArray = (Array)(object)t9;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T9>()) {
						IList asList = (IList)t9;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t9);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t10 != null) {
					if (IsArrayNotBuffer<T10>()) {
						Array asArray = (Array)(object)t10;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T10>()) {
						IList asList = (IList)t10;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t10);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t11 != null) {
					if (IsArrayNotBuffer<T11>()) {
						Array asArray = (Array)(object)t11;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T11>()) {
						IList asList = (IList)t11;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t11);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t12 != null) {
					if (IsArrayNotBuffer<T12>()) {
						Array asArray = (Array)(object)t12;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T12>()) {
						IList asList = (IList)t12;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t12);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t13 != null) {
					if (IsArrayNotBuffer<T13>()) {
						Array asArray = (Array)(object)t13;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T13>()) {
						IList asList = (IList)t13;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t13);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t14 != null) {
					if (IsArrayNotBuffer<T14>()) {
						Array asArray = (Array)(object)t14;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T14>()) {
						IList asList = (IList)t14;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t14);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t15 != null) {
					if (IsArrayNotBuffer<T15>()) {
						Array asArray = (Array)(object)t15;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T15>()) {
						IList asList = (IList)t15;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t15);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t16 != null) {
					if (IsArrayNotBuffer<T16>()) {
						Array asArray = (Array)(object)t16;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T16>()) {
						IList asList = (IList)t16;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t16);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				State.Call(argN, LuauState.LUA_MULTRET);
				int returnCount = State.GetTop() - oldTop;

				TReturn? retval;
				if (ValueTupleAccessor.IsValueTupleType(typeof(TReturn))) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
				} else if (typeof(TReturn).IsArray) {
					Array result = Array.CreateInstanceFromArrayType(typeof(TReturn), returnCount);
					State.TryToManyObjectsArray(-returnCount, ref result, allowUnsafePartialCommit: true);
					retval = (TReturn)(object)result;
				// No ImmutableArray here. No way to do it nongenerically, want to avoid reflection
				} else {
					State.TryToObject(-1, out retval);
				}
				return retval;
			} finally {
				State.ExitLock();
			}
		}

		/// <summary>
		/// Invokes this function using the provided parameter types.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public void Call<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>(T1? t1, T2? t2, T3? t3, T4? t4, T5? t5, T6? t6, T7? t7, T8? t8, T9? t9, T10? t10, T11? t11, T12? t12, T13? t13, T14? t14, T15? t15, T16? t16) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				PushToStack();
				int argN = 0;
				if (t1 != null) {
					if (IsArrayNotBuffer<T1>()) {
						Array asArray = (Array)(object)t1;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T1>()) {
						IList asList = (IList)t1;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t1);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t2 != null) {
					if (IsArrayNotBuffer<T2>()) {
						Array asArray = (Array)(object)t2;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T2>()) {
						IList asList = (IList)t2;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t2);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t3 != null) {
					if (IsArrayNotBuffer<T3>()) {
						Array asArray = (Array)(object)t3;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T3>()) {
						IList asList = (IList)t3;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t3);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t4 != null) {
					if (IsArrayNotBuffer<T4>()) {
						Array asArray = (Array)(object)t4;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T4>()) {
						IList asList = (IList)t4;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t4);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t5 != null) {
					if (IsArrayNotBuffer<T5>()) {
						Array asArray = (Array)(object)t5;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T5>()) {
						IList asList = (IList)t5;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t5);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t6 != null) {
					if (IsArrayNotBuffer<T6>()) {
						Array asArray = (Array)(object)t6;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T6>()) {
						IList asList = (IList)t6;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t6);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t7 != null) {
					if (IsArrayNotBuffer<T7>()) {
						Array asArray = (Array)(object)t7;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T7>()) {
						IList asList = (IList)t7;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t7);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t8 != null) {
					if (IsArrayNotBuffer<T8>()) {
						Array asArray = (Array)(object)t8;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T8>()) {
						IList asList = (IList)t8;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t8);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t9 != null) {
					if (IsArrayNotBuffer<T9>()) {
						Array asArray = (Array)(object)t9;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T9>()) {
						IList asList = (IList)t9;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t9);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t10 != null) {
					if (IsArrayNotBuffer<T10>()) {
						Array asArray = (Array)(object)t10;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T10>()) {
						IList asList = (IList)t10;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t10);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t11 != null) {
					if (IsArrayNotBuffer<T11>()) {
						Array asArray = (Array)(object)t11;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T11>()) {
						IList asList = (IList)t11;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t11);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t12 != null) {
					if (IsArrayNotBuffer<T12>()) {
						Array asArray = (Array)(object)t12;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T12>()) {
						IList asList = (IList)t12;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t12);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t13 != null) {
					if (IsArrayNotBuffer<T13>()) {
						Array asArray = (Array)(object)t13;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T13>()) {
						IList asList = (IList)t13;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t13);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t14 != null) {
					if (IsArrayNotBuffer<T14>()) {
						Array asArray = (Array)(object)t14;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T14>()) {
						IList asList = (IList)t14;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t14);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t15 != null) {
					if (IsArrayNotBuffer<T15>()) {
						Array asArray = (Array)(object)t15;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T15>()) {
						IList asList = (IList)t15;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t15);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				if (t16 != null) {
					if (IsArrayNotBuffer<T16>()) {
						Array asArray = (Array)(object)t16;
						State.PushArray(asArray, false);
						argN += asArray.Length;
					} else if (IsImmutableArrayNotBuffer<T16>()) {
						IList asList = (IList)t16;
						State.PushArray(asList, false);
						argN += asList.Count;
					} else {
						State.Push(t16);
						argN++;
					}
				} else {
					State.PushNil();
					argN++;
				}
				State.Call(argN, 0);
			} finally {
				State.ExitLock();
			}
		}


	}
}