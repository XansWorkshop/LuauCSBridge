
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
				State.Push(t1);
				State.Call(1, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjects(-returnCount, out retval);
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
				State.Push(t1);
				State.Call(1, 0);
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
				State.Push(t1);
				State.Push(t2);
				State.Call(2, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjects(-returnCount, out retval);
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
				State.Push(t1);
				State.Push(t2);
				State.Call(2, 0);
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
				State.Push(t1);
				State.Push(t2);
				State.Push(t3);
				State.Call(3, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjects(-returnCount, out retval);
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
				State.Push(t1);
				State.Push(t2);
				State.Push(t3);
				State.Call(3, 0);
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
				State.Push(t1);
				State.Push(t2);
				State.Push(t3);
				State.Push(t4);
				State.Call(4, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjects(-returnCount, out retval);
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
				State.Push(t1);
				State.Push(t2);
				State.Push(t3);
				State.Push(t4);
				State.Call(4, 0);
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
				State.Push(t1);
				State.Push(t2);
				State.Push(t3);
				State.Push(t4);
				State.Push(t5);
				State.Call(5, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjects(-returnCount, out retval);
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
				State.Push(t1);
				State.Push(t2);
				State.Push(t3);
				State.Push(t4);
				State.Push(t5);
				State.Call(5, 0);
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
				State.Push(t1);
				State.Push(t2);
				State.Push(t3);
				State.Push(t4);
				State.Push(t5);
				State.Push(t6);
				State.Call(6, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjects(-returnCount, out retval);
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
				State.Push(t1);
				State.Push(t2);
				State.Push(t3);
				State.Push(t4);
				State.Push(t5);
				State.Push(t6);
				State.Call(6, 0);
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
				State.Push(t1);
				State.Push(t2);
				State.Push(t3);
				State.Push(t4);
				State.Push(t5);
				State.Push(t6);
				State.Push(t7);
				State.Call(7, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjects(-returnCount, out retval);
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
				State.Push(t1);
				State.Push(t2);
				State.Push(t3);
				State.Push(t4);
				State.Push(t5);
				State.Push(t6);
				State.Push(t7);
				State.Call(7, 0);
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
				State.Push(t1);
				State.Push(t2);
				State.Push(t3);
				State.Push(t4);
				State.Push(t5);
				State.Push(t6);
				State.Push(t7);
				State.Push(t8);
				State.Call(8, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjects(-returnCount, out retval);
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
				State.Push(t1);
				State.Push(t2);
				State.Push(t3);
				State.Push(t4);
				State.Push(t5);
				State.Push(t6);
				State.Push(t7);
				State.Push(t8);
				State.Call(8, 0);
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
				State.Push(t1);
				State.Push(t2);
				State.Push(t3);
				State.Push(t4);
				State.Push(t5);
				State.Push(t6);
				State.Push(t7);
				State.Push(t8);
				State.Push(t9);
				State.Call(9, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjects(-returnCount, out retval);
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
				State.Push(t1);
				State.Push(t2);
				State.Push(t3);
				State.Push(t4);
				State.Push(t5);
				State.Push(t6);
				State.Push(t7);
				State.Push(t8);
				State.Push(t9);
				State.Call(9, 0);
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
				State.Push(t1);
				State.Push(t2);
				State.Push(t3);
				State.Push(t4);
				State.Push(t5);
				State.Push(t6);
				State.Push(t7);
				State.Push(t8);
				State.Push(t9);
				State.Push(t10);
				State.Call(10, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjects(-returnCount, out retval);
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
				State.Push(t1);
				State.Push(t2);
				State.Push(t3);
				State.Push(t4);
				State.Push(t5);
				State.Push(t6);
				State.Push(t7);
				State.Push(t8);
				State.Push(t9);
				State.Push(t10);
				State.Call(10, 0);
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
				State.Push(t1);
				State.Push(t2);
				State.Push(t3);
				State.Push(t4);
				State.Push(t5);
				State.Push(t6);
				State.Push(t7);
				State.Push(t8);
				State.Push(t9);
				State.Push(t10);
				State.Push(t11);
				State.Call(11, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjects(-returnCount, out retval);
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
				State.Push(t1);
				State.Push(t2);
				State.Push(t3);
				State.Push(t4);
				State.Push(t5);
				State.Push(t6);
				State.Push(t7);
				State.Push(t8);
				State.Push(t9);
				State.Push(t10);
				State.Push(t11);
				State.Call(11, 0);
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
				State.Push(t1);
				State.Push(t2);
				State.Push(t3);
				State.Push(t4);
				State.Push(t5);
				State.Push(t6);
				State.Push(t7);
				State.Push(t8);
				State.Push(t9);
				State.Push(t10);
				State.Push(t11);
				State.Push(t12);
				State.Call(12, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjects(-returnCount, out retval);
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
				State.Push(t1);
				State.Push(t2);
				State.Push(t3);
				State.Push(t4);
				State.Push(t5);
				State.Push(t6);
				State.Push(t7);
				State.Push(t8);
				State.Push(t9);
				State.Push(t10);
				State.Push(t11);
				State.Push(t12);
				State.Call(12, 0);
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
				State.Push(t1);
				State.Push(t2);
				State.Push(t3);
				State.Push(t4);
				State.Push(t5);
				State.Push(t6);
				State.Push(t7);
				State.Push(t8);
				State.Push(t9);
				State.Push(t10);
				State.Push(t11);
				State.Push(t12);
				State.Push(t13);
				State.Call(13, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjects(-returnCount, out retval);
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
				State.Push(t1);
				State.Push(t2);
				State.Push(t3);
				State.Push(t4);
				State.Push(t5);
				State.Push(t6);
				State.Push(t7);
				State.Push(t8);
				State.Push(t9);
				State.Push(t10);
				State.Push(t11);
				State.Push(t12);
				State.Push(t13);
				State.Call(13, 0);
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
				State.Push(t1);
				State.Push(t2);
				State.Push(t3);
				State.Push(t4);
				State.Push(t5);
				State.Push(t6);
				State.Push(t7);
				State.Push(t8);
				State.Push(t9);
				State.Push(t10);
				State.Push(t11);
				State.Push(t12);
				State.Push(t13);
				State.Push(t14);
				State.Call(14, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjects(-returnCount, out retval);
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
				State.Push(t1);
				State.Push(t2);
				State.Push(t3);
				State.Push(t4);
				State.Push(t5);
				State.Push(t6);
				State.Push(t7);
				State.Push(t8);
				State.Push(t9);
				State.Push(t10);
				State.Push(t11);
				State.Push(t12);
				State.Push(t13);
				State.Push(t14);
				State.Call(14, 0);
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
				State.Push(t1);
				State.Push(t2);
				State.Push(t3);
				State.Push(t4);
				State.Push(t5);
				State.Push(t6);
				State.Push(t7);
				State.Push(t8);
				State.Push(t9);
				State.Push(t10);
				State.Push(t11);
				State.Push(t12);
				State.Push(t13);
				State.Push(t14);
				State.Push(t15);
				State.Call(15, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjects(-returnCount, out retval);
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
				State.Push(t1);
				State.Push(t2);
				State.Push(t3);
				State.Push(t4);
				State.Push(t5);
				State.Push(t6);
				State.Push(t7);
				State.Push(t8);
				State.Push(t9);
				State.Push(t10);
				State.Push(t11);
				State.Push(t12);
				State.Push(t13);
				State.Push(t14);
				State.Push(t15);
				State.Call(15, 0);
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
				State.Push(t1);
				State.Push(t2);
				State.Push(t3);
				State.Push(t4);
				State.Push(t5);
				State.Push(t6);
				State.Push(t7);
				State.Push(t8);
				State.Push(t9);
				State.Push(t10);
				State.Push(t11);
				State.Push(t12);
				State.Push(t13);
				State.Push(t14);
				State.Push(t15);
				State.Push(t16);
				State.Call(16, returnCount);

				TReturn? retval;
				if (isTupleType) {
					State.TryToManyObjects(-returnCount, out retval);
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
				State.Push(t1);
				State.Push(t2);
				State.Push(t3);
				State.Push(t4);
				State.Push(t5);
				State.Push(t6);
				State.Push(t7);
				State.Push(t8);
				State.Push(t9);
				State.Push(t10);
				State.Push(t11);
				State.Push(t12);
				State.Push(t13);
				State.Push(t14);
				State.Push(t15);
				State.Push(t16);
				State.Call(16, 0);
			} finally {
				State.ExitLock();
			}
		}


	}
}