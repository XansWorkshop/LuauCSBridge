
using System;
using System.CodeDom.Compiler;

using Luau.API.Access;

namespace Luau.API.Types {
	partial class StrongFunctionReference {

		/// <summary>
		/// Wraps this function in the provided <c>Func</c> delegate type, allowing it to be invoked from C#.
		/// To return multiple values, the return parameter can be a <see cref="ValueTuple"/> type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.CreateDelegate.tt", "1.0.0")]
		public Func<T1?, TReturn?> CreateFunc<T1, TReturn>() => CallReturning<T1?, TReturn>;

		/// <summary>
		/// Wraps this function in the provided <c>Action</c> delegate type, allowing it to be invoked from C#.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.CreateDelegate.tt", "1.0.0")]
		public Action<T1?> CreateAction<T1>() => Call<T1?>;

		/// <summary>
		/// Wraps this function in the provided <c>Func</c> delegate type, allowing it to be invoked from C#.
		/// To return multiple values, the return parameter can be a <see cref="ValueTuple"/> type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.CreateDelegate.tt", "1.0.0")]
		public Func<T1?, T2?, TReturn?> CreateFunc<T1, T2, TReturn>() => CallReturning<T1?, T2?, TReturn>;

		/// <summary>
		/// Wraps this function in the provided <c>Action</c> delegate type, allowing it to be invoked from C#.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.CreateDelegate.tt", "1.0.0")]
		public Action<T1?, T2?> CreateAction<T1, T2>() => Call<T1?, T2?>;

		/// <summary>
		/// Wraps this function in the provided <c>Func</c> delegate type, allowing it to be invoked from C#.
		/// To return multiple values, the return parameter can be a <see cref="ValueTuple"/> type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.CreateDelegate.tt", "1.0.0")]
		public Func<T1?, T2?, T3?, TReturn?> CreateFunc<T1, T2, T3, TReturn>() => CallReturning<T1?, T2?, T3?, TReturn>;

		/// <summary>
		/// Wraps this function in the provided <c>Action</c> delegate type, allowing it to be invoked from C#.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.CreateDelegate.tt", "1.0.0")]
		public Action<T1?, T2?, T3?> CreateAction<T1, T2, T3>() => Call<T1?, T2?, T3?>;

		/// <summary>
		/// Wraps this function in the provided <c>Func</c> delegate type, allowing it to be invoked from C#.
		/// To return multiple values, the return parameter can be a <see cref="ValueTuple"/> type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.CreateDelegate.tt", "1.0.0")]
		public Func<T1?, T2?, T3?, T4?, TReturn?> CreateFunc<T1, T2, T3, T4, TReturn>() => CallReturning<T1?, T2?, T3?, T4?, TReturn>;

		/// <summary>
		/// Wraps this function in the provided <c>Action</c> delegate type, allowing it to be invoked from C#.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.CreateDelegate.tt", "1.0.0")]
		public Action<T1?, T2?, T3?, T4?> CreateAction<T1, T2, T3, T4>() => Call<T1?, T2?, T3?, T4?>;

		/// <summary>
		/// Wraps this function in the provided <c>Func</c> delegate type, allowing it to be invoked from C#.
		/// To return multiple values, the return parameter can be a <see cref="ValueTuple"/> type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.CreateDelegate.tt", "1.0.0")]
		public Func<T1?, T2?, T3?, T4?, T5?, TReturn?> CreateFunc<T1, T2, T3, T4, T5, TReturn>() => CallReturning<T1?, T2?, T3?, T4?, T5?, TReturn>;

		/// <summary>
		/// Wraps this function in the provided <c>Action</c> delegate type, allowing it to be invoked from C#.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.CreateDelegate.tt", "1.0.0")]
		public Action<T1?, T2?, T3?, T4?, T5?> CreateAction<T1, T2, T3, T4, T5>() => Call<T1?, T2?, T3?, T4?, T5?>;

		/// <summary>
		/// Wraps this function in the provided <c>Func</c> delegate type, allowing it to be invoked from C#.
		/// To return multiple values, the return parameter can be a <see cref="ValueTuple"/> type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.CreateDelegate.tt", "1.0.0")]
		public Func<T1?, T2?, T3?, T4?, T5?, T6?, TReturn?> CreateFunc<T1, T2, T3, T4, T5, T6, TReturn>() => CallReturning<T1?, T2?, T3?, T4?, T5?, T6?, TReturn>;

		/// <summary>
		/// Wraps this function in the provided <c>Action</c> delegate type, allowing it to be invoked from C#.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.CreateDelegate.tt", "1.0.0")]
		public Action<T1?, T2?, T3?, T4?, T5?, T6?> CreateAction<T1, T2, T3, T4, T5, T6>() => Call<T1?, T2?, T3?, T4?, T5?, T6?>;

		/// <summary>
		/// Wraps this function in the provided <c>Func</c> delegate type, allowing it to be invoked from C#.
		/// To return multiple values, the return parameter can be a <see cref="ValueTuple"/> type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.CreateDelegate.tt", "1.0.0")]
		public Func<T1?, T2?, T3?, T4?, T5?, T6?, T7?, TReturn?> CreateFunc<T1, T2, T3, T4, T5, T6, T7, TReturn>() => CallReturning<T1?, T2?, T3?, T4?, T5?, T6?, T7?, TReturn>;

		/// <summary>
		/// Wraps this function in the provided <c>Action</c> delegate type, allowing it to be invoked from C#.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.CreateDelegate.tt", "1.0.0")]
		public Action<T1?, T2?, T3?, T4?, T5?, T6?, T7?> CreateAction<T1, T2, T3, T4, T5, T6, T7>() => Call<T1?, T2?, T3?, T4?, T5?, T6?, T7?>;

		/// <summary>
		/// Wraps this function in the provided <c>Func</c> delegate type, allowing it to be invoked from C#.
		/// To return multiple values, the return parameter can be a <see cref="ValueTuple"/> type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.CreateDelegate.tt", "1.0.0")]
		public Func<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, TReturn?> CreateFunc<T1, T2, T3, T4, T5, T6, T7, T8, TReturn>() => CallReturning<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, TReturn>;

		/// <summary>
		/// Wraps this function in the provided <c>Action</c> delegate type, allowing it to be invoked from C#.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.CreateDelegate.tt", "1.0.0")]
		public Action<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?> CreateAction<T1, T2, T3, T4, T5, T6, T7, T8>() => Call<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?>;

		/// <summary>
		/// Wraps this function in the provided <c>Func</c> delegate type, allowing it to be invoked from C#.
		/// To return multiple values, the return parameter can be a <see cref="ValueTuple"/> type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.CreateDelegate.tt", "1.0.0")]
		public Func<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, T9?, TReturn?> CreateFunc<T1, T2, T3, T4, T5, T6, T7, T8, T9, TReturn>() => CallReturning<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, T9?, TReturn>;

		/// <summary>
		/// Wraps this function in the provided <c>Action</c> delegate type, allowing it to be invoked from C#.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.CreateDelegate.tt", "1.0.0")]
		public Action<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, T9?> CreateAction<T1, T2, T3, T4, T5, T6, T7, T8, T9>() => Call<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, T9?>;

		/// <summary>
		/// Wraps this function in the provided <c>Func</c> delegate type, allowing it to be invoked from C#.
		/// To return multiple values, the return parameter can be a <see cref="ValueTuple"/> type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.CreateDelegate.tt", "1.0.0")]
		public Func<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, T9?, T10?, TReturn?> CreateFunc<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, TReturn>() => CallReturning<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, T9?, T10?, TReturn>;

		/// <summary>
		/// Wraps this function in the provided <c>Action</c> delegate type, allowing it to be invoked from C#.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.CreateDelegate.tt", "1.0.0")]
		public Action<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, T9?, T10?> CreateAction<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10>() => Call<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, T9?, T10?>;

		/// <summary>
		/// Wraps this function in the provided <c>Func</c> delegate type, allowing it to be invoked from C#.
		/// To return multiple values, the return parameter can be a <see cref="ValueTuple"/> type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.CreateDelegate.tt", "1.0.0")]
		public Func<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, T9?, T10?, T11?, TReturn?> CreateFunc<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, TReturn>() => CallReturning<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, T9?, T10?, T11?, TReturn>;

		/// <summary>
		/// Wraps this function in the provided <c>Action</c> delegate type, allowing it to be invoked from C#.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.CreateDelegate.tt", "1.0.0")]
		public Action<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, T9?, T10?, T11?> CreateAction<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11>() => Call<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, T9?, T10?, T11?>;

		/// <summary>
		/// Wraps this function in the provided <c>Func</c> delegate type, allowing it to be invoked from C#.
		/// To return multiple values, the return parameter can be a <see cref="ValueTuple"/> type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.CreateDelegate.tt", "1.0.0")]
		public Func<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, T9?, T10?, T11?, T12?, TReturn?> CreateFunc<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, TReturn>() => CallReturning<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, T9?, T10?, T11?, T12?, TReturn>;

		/// <summary>
		/// Wraps this function in the provided <c>Action</c> delegate type, allowing it to be invoked from C#.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.CreateDelegate.tt", "1.0.0")]
		public Action<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, T9?, T10?, T11?, T12?> CreateAction<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12>() => Call<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, T9?, T10?, T11?, T12?>;

		/// <summary>
		/// Wraps this function in the provided <c>Func</c> delegate type, allowing it to be invoked from C#.
		/// To return multiple values, the return parameter can be a <see cref="ValueTuple"/> type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.CreateDelegate.tt", "1.0.0")]
		public Func<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, T9?, T10?, T11?, T12?, T13?, TReturn?> CreateFunc<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, TReturn>() => CallReturning<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, T9?, T10?, T11?, T12?, T13?, TReturn>;

		/// <summary>
		/// Wraps this function in the provided <c>Action</c> delegate type, allowing it to be invoked from C#.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.CreateDelegate.tt", "1.0.0")]
		public Action<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, T9?, T10?, T11?, T12?, T13?> CreateAction<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13>() => Call<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, T9?, T10?, T11?, T12?, T13?>;

		/// <summary>
		/// Wraps this function in the provided <c>Func</c> delegate type, allowing it to be invoked from C#.
		/// To return multiple values, the return parameter can be a <see cref="ValueTuple"/> type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.CreateDelegate.tt", "1.0.0")]
		public Func<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, T9?, T10?, T11?, T12?, T13?, T14?, TReturn?> CreateFunc<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, TReturn>() => CallReturning<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, T9?, T10?, T11?, T12?, T13?, T14?, TReturn>;

		/// <summary>
		/// Wraps this function in the provided <c>Action</c> delegate type, allowing it to be invoked from C#.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.CreateDelegate.tt", "1.0.0")]
		public Action<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, T9?, T10?, T11?, T12?, T13?, T14?> CreateAction<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14>() => Call<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, T9?, T10?, T11?, T12?, T13?, T14?>;

		/// <summary>
		/// Wraps this function in the provided <c>Func</c> delegate type, allowing it to be invoked from C#.
		/// To return multiple values, the return parameter can be a <see cref="ValueTuple"/> type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.CreateDelegate.tt", "1.0.0")]
		public Func<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, T9?, T10?, T11?, T12?, T13?, T14?, T15?, TReturn?> CreateFunc<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, TReturn>() => CallReturning<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, T9?, T10?, T11?, T12?, T13?, T14?, T15?, TReturn>;

		/// <summary>
		/// Wraps this function in the provided <c>Action</c> delegate type, allowing it to be invoked from C#.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.CreateDelegate.tt", "1.0.0")]
		public Action<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, T9?, T10?, T11?, T12?, T13?, T14?, T15?> CreateAction<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15>() => Call<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, T9?, T10?, T11?, T12?, T13?, T14?, T15?>;

		/// <summary>
		/// Wraps this function in the provided <c>Func</c> delegate type, allowing it to be invoked from C#.
		/// To return multiple values, the return parameter can be a <see cref="ValueTuple"/> type.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.CreateDelegate.tt", "1.0.0")]
		public Func<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, T9?, T10?, T11?, T12?, T13?, T14?, T15?, T16?, TReturn?> CreateFunc<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16, TReturn>() => CallReturning<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, T9?, T10?, T11?, T12?, T13?, T14?, T15?, T16?, TReturn>;

		/// <summary>
		/// Wraps this function in the provided <c>Action</c> delegate type, allowing it to be invoked from C#.
		/// </summary>
		/// <returns></returns>
		[GeneratedCode("StrongFunctionReference.CreateDelegate.tt", "1.0.0")]
		public Action<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, T9?, T10?, T11?, T12?, T13?, T14?, T15?, T16?> CreateAction<T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T12, T13, T14, T15, T16>() => Call<T1?, T2?, T3?, T4?, T5?, T6?, T7?, T8?, T9?, T10?, T11?, T12?, T13?, T14?, T15?, T16?>;


	}
}