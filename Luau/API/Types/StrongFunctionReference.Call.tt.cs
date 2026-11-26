
using System;
using System.CodeDom.Compiler;

using Luau.API.Access;

namespace Luau.API.Types {
	partial class StrongFunctionReference {

		/// <summary>
		/// Invokes this function using the provided parameter types and return type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.Call.tt", "1.0.0")]
		public TReturn? CallReturning<T1, TReturn>(T1? t1) {
			ObjectDisposedException.ThrowIf(!IsValid, this);
			State.EnterLock();
			try {
				bool isTupleType = ValueTupleAccessor.IsValueTupleType(typeof(TReturn));
				int returnCount = isTupleType ? ValueTupleAccessor.GetValueTupleSize(typeof(TReturn)) : 1;

				PushToStack();
				int argN = 0;
				if (typeof(T1).IsArray && t1 != null) {
					Array asArray = (Array)(object)t1;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t1);
					argN++;
				}
				State.Call(argN, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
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
				if (typeof(T1).IsArray && t1 != null) {
					Array asArray = (Array)(object)t1;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t1);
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
				bool isTupleType = ValueTupleAccessor.IsValueTupleType(typeof(TReturn));
				int returnCount = isTupleType ? ValueTupleAccessor.GetValueTupleSize(typeof(TReturn)) : 1;

				PushToStack();
				int argN = 0;
				if (typeof(T1).IsArray && t1 != null) {
					Array asArray = (Array)(object)t1;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t1);
					argN++;
				}
				if (typeof(T2).IsArray && t2 != null) {
					Array asArray = (Array)(object)t2;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t2);
					argN++;
				}
				State.Call(argN, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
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
				if (typeof(T1).IsArray && t1 != null) {
					Array asArray = (Array)(object)t1;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t1);
					argN++;
				}
				if (typeof(T2).IsArray && t2 != null) {
					Array asArray = (Array)(object)t2;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t2);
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
				bool isTupleType = ValueTupleAccessor.IsValueTupleType(typeof(TReturn));
				int returnCount = isTupleType ? ValueTupleAccessor.GetValueTupleSize(typeof(TReturn)) : 1;

				PushToStack();
				int argN = 0;
				if (typeof(T1).IsArray && t1 != null) {
					Array asArray = (Array)(object)t1;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t1);
					argN++;
				}
				if (typeof(T2).IsArray && t2 != null) {
					Array asArray = (Array)(object)t2;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t2);
					argN++;
				}
				if (typeof(T3).IsArray && t3 != null) {
					Array asArray = (Array)(object)t3;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t3);
					argN++;
				}
				State.Call(argN, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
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
				if (typeof(T1).IsArray && t1 != null) {
					Array asArray = (Array)(object)t1;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t1);
					argN++;
				}
				if (typeof(T2).IsArray && t2 != null) {
					Array asArray = (Array)(object)t2;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t2);
					argN++;
				}
				if (typeof(T3).IsArray && t3 != null) {
					Array asArray = (Array)(object)t3;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t3);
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
				bool isTupleType = ValueTupleAccessor.IsValueTupleType(typeof(TReturn));
				int returnCount = isTupleType ? ValueTupleAccessor.GetValueTupleSize(typeof(TReturn)) : 1;

				PushToStack();
				int argN = 0;
				if (typeof(T1).IsArray && t1 != null) {
					Array asArray = (Array)(object)t1;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t1);
					argN++;
				}
				if (typeof(T2).IsArray && t2 != null) {
					Array asArray = (Array)(object)t2;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t2);
					argN++;
				}
				if (typeof(T3).IsArray && t3 != null) {
					Array asArray = (Array)(object)t3;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t3);
					argN++;
				}
				if (typeof(T4).IsArray && t4 != null) {
					Array asArray = (Array)(object)t4;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t4);
					argN++;
				}
				State.Call(argN, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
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
				if (typeof(T1).IsArray && t1 != null) {
					Array asArray = (Array)(object)t1;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t1);
					argN++;
				}
				if (typeof(T2).IsArray && t2 != null) {
					Array asArray = (Array)(object)t2;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t2);
					argN++;
				}
				if (typeof(T3).IsArray && t3 != null) {
					Array asArray = (Array)(object)t3;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t3);
					argN++;
				}
				if (typeof(T4).IsArray && t4 != null) {
					Array asArray = (Array)(object)t4;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t4);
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
				bool isTupleType = ValueTupleAccessor.IsValueTupleType(typeof(TReturn));
				int returnCount = isTupleType ? ValueTupleAccessor.GetValueTupleSize(typeof(TReturn)) : 1;

				PushToStack();
				int argN = 0;
				if (typeof(T1).IsArray && t1 != null) {
					Array asArray = (Array)(object)t1;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t1);
					argN++;
				}
				if (typeof(T2).IsArray && t2 != null) {
					Array asArray = (Array)(object)t2;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t2);
					argN++;
				}
				if (typeof(T3).IsArray && t3 != null) {
					Array asArray = (Array)(object)t3;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t3);
					argN++;
				}
				if (typeof(T4).IsArray && t4 != null) {
					Array asArray = (Array)(object)t4;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t4);
					argN++;
				}
				if (typeof(T5).IsArray && t5 != null) {
					Array asArray = (Array)(object)t5;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t5);
					argN++;
				}
				State.Call(argN, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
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
				if (typeof(T1).IsArray && t1 != null) {
					Array asArray = (Array)(object)t1;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t1);
					argN++;
				}
				if (typeof(T2).IsArray && t2 != null) {
					Array asArray = (Array)(object)t2;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t2);
					argN++;
				}
				if (typeof(T3).IsArray && t3 != null) {
					Array asArray = (Array)(object)t3;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t3);
					argN++;
				}
				if (typeof(T4).IsArray && t4 != null) {
					Array asArray = (Array)(object)t4;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t4);
					argN++;
				}
				if (typeof(T5).IsArray && t5 != null) {
					Array asArray = (Array)(object)t5;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t5);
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
				bool isTupleType = ValueTupleAccessor.IsValueTupleType(typeof(TReturn));
				int returnCount = isTupleType ? ValueTupleAccessor.GetValueTupleSize(typeof(TReturn)) : 1;

				PushToStack();
				int argN = 0;
				if (typeof(T1).IsArray && t1 != null) {
					Array asArray = (Array)(object)t1;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t1);
					argN++;
				}
				if (typeof(T2).IsArray && t2 != null) {
					Array asArray = (Array)(object)t2;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t2);
					argN++;
				}
				if (typeof(T3).IsArray && t3 != null) {
					Array asArray = (Array)(object)t3;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t3);
					argN++;
				}
				if (typeof(T4).IsArray && t4 != null) {
					Array asArray = (Array)(object)t4;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t4);
					argN++;
				}
				if (typeof(T5).IsArray && t5 != null) {
					Array asArray = (Array)(object)t5;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t5);
					argN++;
				}
				if (typeof(T6).IsArray && t6 != null) {
					Array asArray = (Array)(object)t6;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t6);
					argN++;
				}
				State.Call(argN, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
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
				if (typeof(T1).IsArray && t1 != null) {
					Array asArray = (Array)(object)t1;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t1);
					argN++;
				}
				if (typeof(T2).IsArray && t2 != null) {
					Array asArray = (Array)(object)t2;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t2);
					argN++;
				}
				if (typeof(T3).IsArray && t3 != null) {
					Array asArray = (Array)(object)t3;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t3);
					argN++;
				}
				if (typeof(T4).IsArray && t4 != null) {
					Array asArray = (Array)(object)t4;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t4);
					argN++;
				}
				if (typeof(T5).IsArray && t5 != null) {
					Array asArray = (Array)(object)t5;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t5);
					argN++;
				}
				if (typeof(T6).IsArray && t6 != null) {
					Array asArray = (Array)(object)t6;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t6);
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
				bool isTupleType = ValueTupleAccessor.IsValueTupleType(typeof(TReturn));
				int returnCount = isTupleType ? ValueTupleAccessor.GetValueTupleSize(typeof(TReturn)) : 1;

				PushToStack();
				int argN = 0;
				if (typeof(T1).IsArray && t1 != null) {
					Array asArray = (Array)(object)t1;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t1);
					argN++;
				}
				if (typeof(T2).IsArray && t2 != null) {
					Array asArray = (Array)(object)t2;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t2);
					argN++;
				}
				if (typeof(T3).IsArray && t3 != null) {
					Array asArray = (Array)(object)t3;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t3);
					argN++;
				}
				if (typeof(T4).IsArray && t4 != null) {
					Array asArray = (Array)(object)t4;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t4);
					argN++;
				}
				if (typeof(T5).IsArray && t5 != null) {
					Array asArray = (Array)(object)t5;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t5);
					argN++;
				}
				if (typeof(T6).IsArray && t6 != null) {
					Array asArray = (Array)(object)t6;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t6);
					argN++;
				}
				if (typeof(T7).IsArray && t7 != null) {
					Array asArray = (Array)(object)t7;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t7);
					argN++;
				}
				State.Call(argN, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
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
				if (typeof(T1).IsArray && t1 != null) {
					Array asArray = (Array)(object)t1;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t1);
					argN++;
				}
				if (typeof(T2).IsArray && t2 != null) {
					Array asArray = (Array)(object)t2;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t2);
					argN++;
				}
				if (typeof(T3).IsArray && t3 != null) {
					Array asArray = (Array)(object)t3;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t3);
					argN++;
				}
				if (typeof(T4).IsArray && t4 != null) {
					Array asArray = (Array)(object)t4;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t4);
					argN++;
				}
				if (typeof(T5).IsArray && t5 != null) {
					Array asArray = (Array)(object)t5;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t5);
					argN++;
				}
				if (typeof(T6).IsArray && t6 != null) {
					Array asArray = (Array)(object)t6;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t6);
					argN++;
				}
				if (typeof(T7).IsArray && t7 != null) {
					Array asArray = (Array)(object)t7;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t7);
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
				bool isTupleType = ValueTupleAccessor.IsValueTupleType(typeof(TReturn));
				int returnCount = isTupleType ? ValueTupleAccessor.GetValueTupleSize(typeof(TReturn)) : 1;

				PushToStack();
				int argN = 0;
				if (typeof(T1).IsArray && t1 != null) {
					Array asArray = (Array)(object)t1;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t1);
					argN++;
				}
				if (typeof(T2).IsArray && t2 != null) {
					Array asArray = (Array)(object)t2;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t2);
					argN++;
				}
				if (typeof(T3).IsArray && t3 != null) {
					Array asArray = (Array)(object)t3;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t3);
					argN++;
				}
				if (typeof(T4).IsArray && t4 != null) {
					Array asArray = (Array)(object)t4;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t4);
					argN++;
				}
				if (typeof(T5).IsArray && t5 != null) {
					Array asArray = (Array)(object)t5;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t5);
					argN++;
				}
				if (typeof(T6).IsArray && t6 != null) {
					Array asArray = (Array)(object)t6;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t6);
					argN++;
				}
				if (typeof(T7).IsArray && t7 != null) {
					Array asArray = (Array)(object)t7;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t7);
					argN++;
				}
				if (typeof(T8).IsArray && t8 != null) {
					Array asArray = (Array)(object)t8;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t8);
					argN++;
				}
				State.Call(argN, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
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
				if (typeof(T1).IsArray && t1 != null) {
					Array asArray = (Array)(object)t1;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t1);
					argN++;
				}
				if (typeof(T2).IsArray && t2 != null) {
					Array asArray = (Array)(object)t2;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t2);
					argN++;
				}
				if (typeof(T3).IsArray && t3 != null) {
					Array asArray = (Array)(object)t3;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t3);
					argN++;
				}
				if (typeof(T4).IsArray && t4 != null) {
					Array asArray = (Array)(object)t4;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t4);
					argN++;
				}
				if (typeof(T5).IsArray && t5 != null) {
					Array asArray = (Array)(object)t5;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t5);
					argN++;
				}
				if (typeof(T6).IsArray && t6 != null) {
					Array asArray = (Array)(object)t6;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t6);
					argN++;
				}
				if (typeof(T7).IsArray && t7 != null) {
					Array asArray = (Array)(object)t7;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t7);
					argN++;
				}
				if (typeof(T8).IsArray && t8 != null) {
					Array asArray = (Array)(object)t8;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t8);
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
				bool isTupleType = ValueTupleAccessor.IsValueTupleType(typeof(TReturn));
				int returnCount = isTupleType ? ValueTupleAccessor.GetValueTupleSize(typeof(TReturn)) : 1;

				PushToStack();
				int argN = 0;
				if (typeof(T1).IsArray && t1 != null) {
					Array asArray = (Array)(object)t1;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t1);
					argN++;
				}
				if (typeof(T2).IsArray && t2 != null) {
					Array asArray = (Array)(object)t2;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t2);
					argN++;
				}
				if (typeof(T3).IsArray && t3 != null) {
					Array asArray = (Array)(object)t3;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t3);
					argN++;
				}
				if (typeof(T4).IsArray && t4 != null) {
					Array asArray = (Array)(object)t4;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t4);
					argN++;
				}
				if (typeof(T5).IsArray && t5 != null) {
					Array asArray = (Array)(object)t5;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t5);
					argN++;
				}
				if (typeof(T6).IsArray && t6 != null) {
					Array asArray = (Array)(object)t6;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t6);
					argN++;
				}
				if (typeof(T7).IsArray && t7 != null) {
					Array asArray = (Array)(object)t7;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t7);
					argN++;
				}
				if (typeof(T8).IsArray && t8 != null) {
					Array asArray = (Array)(object)t8;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t8);
					argN++;
				}
				if (typeof(T9).IsArray && t9 != null) {
					Array asArray = (Array)(object)t9;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t9);
					argN++;
				}
				State.Call(argN, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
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
				if (typeof(T1).IsArray && t1 != null) {
					Array asArray = (Array)(object)t1;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t1);
					argN++;
				}
				if (typeof(T2).IsArray && t2 != null) {
					Array asArray = (Array)(object)t2;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t2);
					argN++;
				}
				if (typeof(T3).IsArray && t3 != null) {
					Array asArray = (Array)(object)t3;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t3);
					argN++;
				}
				if (typeof(T4).IsArray && t4 != null) {
					Array asArray = (Array)(object)t4;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t4);
					argN++;
				}
				if (typeof(T5).IsArray && t5 != null) {
					Array asArray = (Array)(object)t5;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t5);
					argN++;
				}
				if (typeof(T6).IsArray && t6 != null) {
					Array asArray = (Array)(object)t6;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t6);
					argN++;
				}
				if (typeof(T7).IsArray && t7 != null) {
					Array asArray = (Array)(object)t7;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t7);
					argN++;
				}
				if (typeof(T8).IsArray && t8 != null) {
					Array asArray = (Array)(object)t8;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t8);
					argN++;
				}
				if (typeof(T9).IsArray && t9 != null) {
					Array asArray = (Array)(object)t9;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t9);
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
				bool isTupleType = ValueTupleAccessor.IsValueTupleType(typeof(TReturn));
				int returnCount = isTupleType ? ValueTupleAccessor.GetValueTupleSize(typeof(TReturn)) : 1;

				PushToStack();
				int argN = 0;
				if (typeof(T1).IsArray && t1 != null) {
					Array asArray = (Array)(object)t1;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t1);
					argN++;
				}
				if (typeof(T2).IsArray && t2 != null) {
					Array asArray = (Array)(object)t2;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t2);
					argN++;
				}
				if (typeof(T3).IsArray && t3 != null) {
					Array asArray = (Array)(object)t3;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t3);
					argN++;
				}
				if (typeof(T4).IsArray && t4 != null) {
					Array asArray = (Array)(object)t4;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t4);
					argN++;
				}
				if (typeof(T5).IsArray && t5 != null) {
					Array asArray = (Array)(object)t5;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t5);
					argN++;
				}
				if (typeof(T6).IsArray && t6 != null) {
					Array asArray = (Array)(object)t6;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t6);
					argN++;
				}
				if (typeof(T7).IsArray && t7 != null) {
					Array asArray = (Array)(object)t7;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t7);
					argN++;
				}
				if (typeof(T8).IsArray && t8 != null) {
					Array asArray = (Array)(object)t8;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t8);
					argN++;
				}
				if (typeof(T9).IsArray && t9 != null) {
					Array asArray = (Array)(object)t9;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t9);
					argN++;
				}
				if (typeof(T10).IsArray && t10 != null) {
					Array asArray = (Array)(object)t10;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t10);
					argN++;
				}
				State.Call(argN, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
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
				if (typeof(T1).IsArray && t1 != null) {
					Array asArray = (Array)(object)t1;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t1);
					argN++;
				}
				if (typeof(T2).IsArray && t2 != null) {
					Array asArray = (Array)(object)t2;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t2);
					argN++;
				}
				if (typeof(T3).IsArray && t3 != null) {
					Array asArray = (Array)(object)t3;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t3);
					argN++;
				}
				if (typeof(T4).IsArray && t4 != null) {
					Array asArray = (Array)(object)t4;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t4);
					argN++;
				}
				if (typeof(T5).IsArray && t5 != null) {
					Array asArray = (Array)(object)t5;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t5);
					argN++;
				}
				if (typeof(T6).IsArray && t6 != null) {
					Array asArray = (Array)(object)t6;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t6);
					argN++;
				}
				if (typeof(T7).IsArray && t7 != null) {
					Array asArray = (Array)(object)t7;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t7);
					argN++;
				}
				if (typeof(T8).IsArray && t8 != null) {
					Array asArray = (Array)(object)t8;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t8);
					argN++;
				}
				if (typeof(T9).IsArray && t9 != null) {
					Array asArray = (Array)(object)t9;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t9);
					argN++;
				}
				if (typeof(T10).IsArray && t10 != null) {
					Array asArray = (Array)(object)t10;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t10);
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
				bool isTupleType = ValueTupleAccessor.IsValueTupleType(typeof(TReturn));
				int returnCount = isTupleType ? ValueTupleAccessor.GetValueTupleSize(typeof(TReturn)) : 1;

				PushToStack();
				int argN = 0;
				if (typeof(T1).IsArray && t1 != null) {
					Array asArray = (Array)(object)t1;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t1);
					argN++;
				}
				if (typeof(T2).IsArray && t2 != null) {
					Array asArray = (Array)(object)t2;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t2);
					argN++;
				}
				if (typeof(T3).IsArray && t3 != null) {
					Array asArray = (Array)(object)t3;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t3);
					argN++;
				}
				if (typeof(T4).IsArray && t4 != null) {
					Array asArray = (Array)(object)t4;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t4);
					argN++;
				}
				if (typeof(T5).IsArray && t5 != null) {
					Array asArray = (Array)(object)t5;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t5);
					argN++;
				}
				if (typeof(T6).IsArray && t6 != null) {
					Array asArray = (Array)(object)t6;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t6);
					argN++;
				}
				if (typeof(T7).IsArray && t7 != null) {
					Array asArray = (Array)(object)t7;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t7);
					argN++;
				}
				if (typeof(T8).IsArray && t8 != null) {
					Array asArray = (Array)(object)t8;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t8);
					argN++;
				}
				if (typeof(T9).IsArray && t9 != null) {
					Array asArray = (Array)(object)t9;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t9);
					argN++;
				}
				if (typeof(T10).IsArray && t10 != null) {
					Array asArray = (Array)(object)t10;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t10);
					argN++;
				}
				if (typeof(T11).IsArray && t11 != null) {
					Array asArray = (Array)(object)t11;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t11);
					argN++;
				}
				State.Call(argN, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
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
				if (typeof(T1).IsArray && t1 != null) {
					Array asArray = (Array)(object)t1;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t1);
					argN++;
				}
				if (typeof(T2).IsArray && t2 != null) {
					Array asArray = (Array)(object)t2;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t2);
					argN++;
				}
				if (typeof(T3).IsArray && t3 != null) {
					Array asArray = (Array)(object)t3;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t3);
					argN++;
				}
				if (typeof(T4).IsArray && t4 != null) {
					Array asArray = (Array)(object)t4;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t4);
					argN++;
				}
				if (typeof(T5).IsArray && t5 != null) {
					Array asArray = (Array)(object)t5;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t5);
					argN++;
				}
				if (typeof(T6).IsArray && t6 != null) {
					Array asArray = (Array)(object)t6;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t6);
					argN++;
				}
				if (typeof(T7).IsArray && t7 != null) {
					Array asArray = (Array)(object)t7;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t7);
					argN++;
				}
				if (typeof(T8).IsArray && t8 != null) {
					Array asArray = (Array)(object)t8;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t8);
					argN++;
				}
				if (typeof(T9).IsArray && t9 != null) {
					Array asArray = (Array)(object)t9;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t9);
					argN++;
				}
				if (typeof(T10).IsArray && t10 != null) {
					Array asArray = (Array)(object)t10;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t10);
					argN++;
				}
				if (typeof(T11).IsArray && t11 != null) {
					Array asArray = (Array)(object)t11;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t11);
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
				bool isTupleType = ValueTupleAccessor.IsValueTupleType(typeof(TReturn));
				int returnCount = isTupleType ? ValueTupleAccessor.GetValueTupleSize(typeof(TReturn)) : 1;

				PushToStack();
				int argN = 0;
				if (typeof(T1).IsArray && t1 != null) {
					Array asArray = (Array)(object)t1;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t1);
					argN++;
				}
				if (typeof(T2).IsArray && t2 != null) {
					Array asArray = (Array)(object)t2;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t2);
					argN++;
				}
				if (typeof(T3).IsArray && t3 != null) {
					Array asArray = (Array)(object)t3;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t3);
					argN++;
				}
				if (typeof(T4).IsArray && t4 != null) {
					Array asArray = (Array)(object)t4;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t4);
					argN++;
				}
				if (typeof(T5).IsArray && t5 != null) {
					Array asArray = (Array)(object)t5;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t5);
					argN++;
				}
				if (typeof(T6).IsArray && t6 != null) {
					Array asArray = (Array)(object)t6;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t6);
					argN++;
				}
				if (typeof(T7).IsArray && t7 != null) {
					Array asArray = (Array)(object)t7;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t7);
					argN++;
				}
				if (typeof(T8).IsArray && t8 != null) {
					Array asArray = (Array)(object)t8;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t8);
					argN++;
				}
				if (typeof(T9).IsArray && t9 != null) {
					Array asArray = (Array)(object)t9;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t9);
					argN++;
				}
				if (typeof(T10).IsArray && t10 != null) {
					Array asArray = (Array)(object)t10;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t10);
					argN++;
				}
				if (typeof(T11).IsArray && t11 != null) {
					Array asArray = (Array)(object)t11;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t11);
					argN++;
				}
				if (typeof(T12).IsArray && t12 != null) {
					Array asArray = (Array)(object)t12;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t12);
					argN++;
				}
				State.Call(argN, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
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
				if (typeof(T1).IsArray && t1 != null) {
					Array asArray = (Array)(object)t1;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t1);
					argN++;
				}
				if (typeof(T2).IsArray && t2 != null) {
					Array asArray = (Array)(object)t2;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t2);
					argN++;
				}
				if (typeof(T3).IsArray && t3 != null) {
					Array asArray = (Array)(object)t3;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t3);
					argN++;
				}
				if (typeof(T4).IsArray && t4 != null) {
					Array asArray = (Array)(object)t4;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t4);
					argN++;
				}
				if (typeof(T5).IsArray && t5 != null) {
					Array asArray = (Array)(object)t5;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t5);
					argN++;
				}
				if (typeof(T6).IsArray && t6 != null) {
					Array asArray = (Array)(object)t6;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t6);
					argN++;
				}
				if (typeof(T7).IsArray && t7 != null) {
					Array asArray = (Array)(object)t7;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t7);
					argN++;
				}
				if (typeof(T8).IsArray && t8 != null) {
					Array asArray = (Array)(object)t8;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t8);
					argN++;
				}
				if (typeof(T9).IsArray && t9 != null) {
					Array asArray = (Array)(object)t9;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t9);
					argN++;
				}
				if (typeof(T10).IsArray && t10 != null) {
					Array asArray = (Array)(object)t10;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t10);
					argN++;
				}
				if (typeof(T11).IsArray && t11 != null) {
					Array asArray = (Array)(object)t11;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t11);
					argN++;
				}
				if (typeof(T12).IsArray && t12 != null) {
					Array asArray = (Array)(object)t12;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t12);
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
				bool isTupleType = ValueTupleAccessor.IsValueTupleType(typeof(TReturn));
				int returnCount = isTupleType ? ValueTupleAccessor.GetValueTupleSize(typeof(TReturn)) : 1;

				PushToStack();
				int argN = 0;
				if (typeof(T1).IsArray && t1 != null) {
					Array asArray = (Array)(object)t1;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t1);
					argN++;
				}
				if (typeof(T2).IsArray && t2 != null) {
					Array asArray = (Array)(object)t2;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t2);
					argN++;
				}
				if (typeof(T3).IsArray && t3 != null) {
					Array asArray = (Array)(object)t3;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t3);
					argN++;
				}
				if (typeof(T4).IsArray && t4 != null) {
					Array asArray = (Array)(object)t4;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t4);
					argN++;
				}
				if (typeof(T5).IsArray && t5 != null) {
					Array asArray = (Array)(object)t5;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t5);
					argN++;
				}
				if (typeof(T6).IsArray && t6 != null) {
					Array asArray = (Array)(object)t6;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t6);
					argN++;
				}
				if (typeof(T7).IsArray && t7 != null) {
					Array asArray = (Array)(object)t7;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t7);
					argN++;
				}
				if (typeof(T8).IsArray && t8 != null) {
					Array asArray = (Array)(object)t8;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t8);
					argN++;
				}
				if (typeof(T9).IsArray && t9 != null) {
					Array asArray = (Array)(object)t9;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t9);
					argN++;
				}
				if (typeof(T10).IsArray && t10 != null) {
					Array asArray = (Array)(object)t10;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t10);
					argN++;
				}
				if (typeof(T11).IsArray && t11 != null) {
					Array asArray = (Array)(object)t11;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t11);
					argN++;
				}
				if (typeof(T12).IsArray && t12 != null) {
					Array asArray = (Array)(object)t12;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t12);
					argN++;
				}
				if (typeof(T13).IsArray && t13 != null) {
					Array asArray = (Array)(object)t13;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t13);
					argN++;
				}
				State.Call(argN, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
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
				if (typeof(T1).IsArray && t1 != null) {
					Array asArray = (Array)(object)t1;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t1);
					argN++;
				}
				if (typeof(T2).IsArray && t2 != null) {
					Array asArray = (Array)(object)t2;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t2);
					argN++;
				}
				if (typeof(T3).IsArray && t3 != null) {
					Array asArray = (Array)(object)t3;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t3);
					argN++;
				}
				if (typeof(T4).IsArray && t4 != null) {
					Array asArray = (Array)(object)t4;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t4);
					argN++;
				}
				if (typeof(T5).IsArray && t5 != null) {
					Array asArray = (Array)(object)t5;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t5);
					argN++;
				}
				if (typeof(T6).IsArray && t6 != null) {
					Array asArray = (Array)(object)t6;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t6);
					argN++;
				}
				if (typeof(T7).IsArray && t7 != null) {
					Array asArray = (Array)(object)t7;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t7);
					argN++;
				}
				if (typeof(T8).IsArray && t8 != null) {
					Array asArray = (Array)(object)t8;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t8);
					argN++;
				}
				if (typeof(T9).IsArray && t9 != null) {
					Array asArray = (Array)(object)t9;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t9);
					argN++;
				}
				if (typeof(T10).IsArray && t10 != null) {
					Array asArray = (Array)(object)t10;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t10);
					argN++;
				}
				if (typeof(T11).IsArray && t11 != null) {
					Array asArray = (Array)(object)t11;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t11);
					argN++;
				}
				if (typeof(T12).IsArray && t12 != null) {
					Array asArray = (Array)(object)t12;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t12);
					argN++;
				}
				if (typeof(T13).IsArray && t13 != null) {
					Array asArray = (Array)(object)t13;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t13);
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
				bool isTupleType = ValueTupleAccessor.IsValueTupleType(typeof(TReturn));
				int returnCount = isTupleType ? ValueTupleAccessor.GetValueTupleSize(typeof(TReturn)) : 1;

				PushToStack();
				int argN = 0;
				if (typeof(T1).IsArray && t1 != null) {
					Array asArray = (Array)(object)t1;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t1);
					argN++;
				}
				if (typeof(T2).IsArray && t2 != null) {
					Array asArray = (Array)(object)t2;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t2);
					argN++;
				}
				if (typeof(T3).IsArray && t3 != null) {
					Array asArray = (Array)(object)t3;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t3);
					argN++;
				}
				if (typeof(T4).IsArray && t4 != null) {
					Array asArray = (Array)(object)t4;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t4);
					argN++;
				}
				if (typeof(T5).IsArray && t5 != null) {
					Array asArray = (Array)(object)t5;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t5);
					argN++;
				}
				if (typeof(T6).IsArray && t6 != null) {
					Array asArray = (Array)(object)t6;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t6);
					argN++;
				}
				if (typeof(T7).IsArray && t7 != null) {
					Array asArray = (Array)(object)t7;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t7);
					argN++;
				}
				if (typeof(T8).IsArray && t8 != null) {
					Array asArray = (Array)(object)t8;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t8);
					argN++;
				}
				if (typeof(T9).IsArray && t9 != null) {
					Array asArray = (Array)(object)t9;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t9);
					argN++;
				}
				if (typeof(T10).IsArray && t10 != null) {
					Array asArray = (Array)(object)t10;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t10);
					argN++;
				}
				if (typeof(T11).IsArray && t11 != null) {
					Array asArray = (Array)(object)t11;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t11);
					argN++;
				}
				if (typeof(T12).IsArray && t12 != null) {
					Array asArray = (Array)(object)t12;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t12);
					argN++;
				}
				if (typeof(T13).IsArray && t13 != null) {
					Array asArray = (Array)(object)t13;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t13);
					argN++;
				}
				if (typeof(T14).IsArray && t14 != null) {
					Array asArray = (Array)(object)t14;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t14);
					argN++;
				}
				State.Call(argN, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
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
				if (typeof(T1).IsArray && t1 != null) {
					Array asArray = (Array)(object)t1;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t1);
					argN++;
				}
				if (typeof(T2).IsArray && t2 != null) {
					Array asArray = (Array)(object)t2;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t2);
					argN++;
				}
				if (typeof(T3).IsArray && t3 != null) {
					Array asArray = (Array)(object)t3;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t3);
					argN++;
				}
				if (typeof(T4).IsArray && t4 != null) {
					Array asArray = (Array)(object)t4;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t4);
					argN++;
				}
				if (typeof(T5).IsArray && t5 != null) {
					Array asArray = (Array)(object)t5;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t5);
					argN++;
				}
				if (typeof(T6).IsArray && t6 != null) {
					Array asArray = (Array)(object)t6;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t6);
					argN++;
				}
				if (typeof(T7).IsArray && t7 != null) {
					Array asArray = (Array)(object)t7;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t7);
					argN++;
				}
				if (typeof(T8).IsArray && t8 != null) {
					Array asArray = (Array)(object)t8;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t8);
					argN++;
				}
				if (typeof(T9).IsArray && t9 != null) {
					Array asArray = (Array)(object)t9;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t9);
					argN++;
				}
				if (typeof(T10).IsArray && t10 != null) {
					Array asArray = (Array)(object)t10;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t10);
					argN++;
				}
				if (typeof(T11).IsArray && t11 != null) {
					Array asArray = (Array)(object)t11;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t11);
					argN++;
				}
				if (typeof(T12).IsArray && t12 != null) {
					Array asArray = (Array)(object)t12;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t12);
					argN++;
				}
				if (typeof(T13).IsArray && t13 != null) {
					Array asArray = (Array)(object)t13;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t13);
					argN++;
				}
				if (typeof(T14).IsArray && t14 != null) {
					Array asArray = (Array)(object)t14;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t14);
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
				bool isTupleType = ValueTupleAccessor.IsValueTupleType(typeof(TReturn));
				int returnCount = isTupleType ? ValueTupleAccessor.GetValueTupleSize(typeof(TReturn)) : 1;

				PushToStack();
				int argN = 0;
				if (typeof(T1).IsArray && t1 != null) {
					Array asArray = (Array)(object)t1;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t1);
					argN++;
				}
				if (typeof(T2).IsArray && t2 != null) {
					Array asArray = (Array)(object)t2;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t2);
					argN++;
				}
				if (typeof(T3).IsArray && t3 != null) {
					Array asArray = (Array)(object)t3;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t3);
					argN++;
				}
				if (typeof(T4).IsArray && t4 != null) {
					Array asArray = (Array)(object)t4;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t4);
					argN++;
				}
				if (typeof(T5).IsArray && t5 != null) {
					Array asArray = (Array)(object)t5;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t5);
					argN++;
				}
				if (typeof(T6).IsArray && t6 != null) {
					Array asArray = (Array)(object)t6;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t6);
					argN++;
				}
				if (typeof(T7).IsArray && t7 != null) {
					Array asArray = (Array)(object)t7;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t7);
					argN++;
				}
				if (typeof(T8).IsArray && t8 != null) {
					Array asArray = (Array)(object)t8;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t8);
					argN++;
				}
				if (typeof(T9).IsArray && t9 != null) {
					Array asArray = (Array)(object)t9;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t9);
					argN++;
				}
				if (typeof(T10).IsArray && t10 != null) {
					Array asArray = (Array)(object)t10;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t10);
					argN++;
				}
				if (typeof(T11).IsArray && t11 != null) {
					Array asArray = (Array)(object)t11;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t11);
					argN++;
				}
				if (typeof(T12).IsArray && t12 != null) {
					Array asArray = (Array)(object)t12;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t12);
					argN++;
				}
				if (typeof(T13).IsArray && t13 != null) {
					Array asArray = (Array)(object)t13;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t13);
					argN++;
				}
				if (typeof(T14).IsArray && t14 != null) {
					Array asArray = (Array)(object)t14;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t14);
					argN++;
				}
				if (typeof(T15).IsArray && t15 != null) {
					Array asArray = (Array)(object)t15;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t15);
					argN++;
				}
				State.Call(argN, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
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
				if (typeof(T1).IsArray && t1 != null) {
					Array asArray = (Array)(object)t1;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t1);
					argN++;
				}
				if (typeof(T2).IsArray && t2 != null) {
					Array asArray = (Array)(object)t2;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t2);
					argN++;
				}
				if (typeof(T3).IsArray && t3 != null) {
					Array asArray = (Array)(object)t3;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t3);
					argN++;
				}
				if (typeof(T4).IsArray && t4 != null) {
					Array asArray = (Array)(object)t4;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t4);
					argN++;
				}
				if (typeof(T5).IsArray && t5 != null) {
					Array asArray = (Array)(object)t5;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t5);
					argN++;
				}
				if (typeof(T6).IsArray && t6 != null) {
					Array asArray = (Array)(object)t6;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t6);
					argN++;
				}
				if (typeof(T7).IsArray && t7 != null) {
					Array asArray = (Array)(object)t7;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t7);
					argN++;
				}
				if (typeof(T8).IsArray && t8 != null) {
					Array asArray = (Array)(object)t8;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t8);
					argN++;
				}
				if (typeof(T9).IsArray && t9 != null) {
					Array asArray = (Array)(object)t9;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t9);
					argN++;
				}
				if (typeof(T10).IsArray && t10 != null) {
					Array asArray = (Array)(object)t10;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t10);
					argN++;
				}
				if (typeof(T11).IsArray && t11 != null) {
					Array asArray = (Array)(object)t11;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t11);
					argN++;
				}
				if (typeof(T12).IsArray && t12 != null) {
					Array asArray = (Array)(object)t12;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t12);
					argN++;
				}
				if (typeof(T13).IsArray && t13 != null) {
					Array asArray = (Array)(object)t13;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t13);
					argN++;
				}
				if (typeof(T14).IsArray && t14 != null) {
					Array asArray = (Array)(object)t14;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t14);
					argN++;
				}
				if (typeof(T15).IsArray && t15 != null) {
					Array asArray = (Array)(object)t15;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t15);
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
				bool isTupleType = ValueTupleAccessor.IsValueTupleType(typeof(TReturn));
				int returnCount = isTupleType ? ValueTupleAccessor.GetValueTupleSize(typeof(TReturn)) : 1;

				PushToStack();
				int argN = 0;
				if (typeof(T1).IsArray && t1 != null) {
					Array asArray = (Array)(object)t1;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t1);
					argN++;
				}
				if (typeof(T2).IsArray && t2 != null) {
					Array asArray = (Array)(object)t2;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t2);
					argN++;
				}
				if (typeof(T3).IsArray && t3 != null) {
					Array asArray = (Array)(object)t3;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t3);
					argN++;
				}
				if (typeof(T4).IsArray && t4 != null) {
					Array asArray = (Array)(object)t4;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t4);
					argN++;
				}
				if (typeof(T5).IsArray && t5 != null) {
					Array asArray = (Array)(object)t5;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t5);
					argN++;
				}
				if (typeof(T6).IsArray && t6 != null) {
					Array asArray = (Array)(object)t6;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t6);
					argN++;
				}
				if (typeof(T7).IsArray && t7 != null) {
					Array asArray = (Array)(object)t7;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t7);
					argN++;
				}
				if (typeof(T8).IsArray && t8 != null) {
					Array asArray = (Array)(object)t8;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t8);
					argN++;
				}
				if (typeof(T9).IsArray && t9 != null) {
					Array asArray = (Array)(object)t9;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t9);
					argN++;
				}
				if (typeof(T10).IsArray && t10 != null) {
					Array asArray = (Array)(object)t10;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t10);
					argN++;
				}
				if (typeof(T11).IsArray && t11 != null) {
					Array asArray = (Array)(object)t11;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t11);
					argN++;
				}
				if (typeof(T12).IsArray && t12 != null) {
					Array asArray = (Array)(object)t12;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t12);
					argN++;
				}
				if (typeof(T13).IsArray && t13 != null) {
					Array asArray = (Array)(object)t13;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t13);
					argN++;
				}
				if (typeof(T14).IsArray && t14 != null) {
					Array asArray = (Array)(object)t14;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t14);
					argN++;
				}
				if (typeof(T15).IsArray && t15 != null) {
					Array asArray = (Array)(object)t15;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t15);
					argN++;
				}
				if (typeof(T16).IsArray && t16 != null) {
					Array asArray = (Array)(object)t16;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t16);
					argN++;
				}
				State.Call(argN, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjectsTuple(-returnCount, out retval);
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
				if (typeof(T1).IsArray && t1 != null) {
					Array asArray = (Array)(object)t1;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t1);
					argN++;
				}
				if (typeof(T2).IsArray && t2 != null) {
					Array asArray = (Array)(object)t2;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t2);
					argN++;
				}
				if (typeof(T3).IsArray && t3 != null) {
					Array asArray = (Array)(object)t3;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t3);
					argN++;
				}
				if (typeof(T4).IsArray && t4 != null) {
					Array asArray = (Array)(object)t4;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t4);
					argN++;
				}
				if (typeof(T5).IsArray && t5 != null) {
					Array asArray = (Array)(object)t5;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t5);
					argN++;
				}
				if (typeof(T6).IsArray && t6 != null) {
					Array asArray = (Array)(object)t6;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t6);
					argN++;
				}
				if (typeof(T7).IsArray && t7 != null) {
					Array asArray = (Array)(object)t7;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t7);
					argN++;
				}
				if (typeof(T8).IsArray && t8 != null) {
					Array asArray = (Array)(object)t8;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t8);
					argN++;
				}
				if (typeof(T9).IsArray && t9 != null) {
					Array asArray = (Array)(object)t9;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t9);
					argN++;
				}
				if (typeof(T10).IsArray && t10 != null) {
					Array asArray = (Array)(object)t10;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t10);
					argN++;
				}
				if (typeof(T11).IsArray && t11 != null) {
					Array asArray = (Array)(object)t11;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t11);
					argN++;
				}
				if (typeof(T12).IsArray && t12 != null) {
					Array asArray = (Array)(object)t12;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t12);
					argN++;
				}
				if (typeof(T13).IsArray && t13 != null) {
					Array asArray = (Array)(object)t13;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t13);
					argN++;
				}
				if (typeof(T14).IsArray && t14 != null) {
					Array asArray = (Array)(object)t14;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t14);
					argN++;
				}
				if (typeof(T15).IsArray && t15 != null) {
					Array asArray = (Array)(object)t15;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t15);
					argN++;
				}
				if (typeof(T16).IsArray && t16 != null) {
					Array asArray = (Array)(object)t16;
					State.PushArray(asArray, false);
					argN += asArray.Length;
				} else {
					State.Push(t16);
					argN++;
				}
				State.Call(argN, 0);
			} finally {
				State.ExitLock();
			}
		}


	}
}