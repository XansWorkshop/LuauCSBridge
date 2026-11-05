using System;
using System.Collections.Generic;
using System.Diagnostics.Contracts;
using System.Net.Security;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Text;

namespace Luau.Interop.Wrapper {

	/// <summary>
	/// Extensions to <see cref="ILGenerator"/> for convenience
	/// </summary>
	public static class ILGeneratorExtensions {

		private static readonly ConditionalWeakTable<ILGenerator, CustomFields> CUSTOM_FIELDS = [];

		[ThreadStatic]
		private static Type? UNSUPPORTED_ILGEN_TYPE;

		/// <summary>
		/// To be used for subroutine/helper IL generator methods which needs to store something in a local variable, but where said local variable
		/// is not relevant to the caller. These variables are unique by type then by name, so reusing the same name will try to recycle an existing
		/// variable if the same name and type combination already exist.
		/// </summary>
		/// <typeparam name="T"></typeparam>
		/// <param name="this">The <see cref="ILGenerator"/> that the local variable belongs to.</param>
		/// <param name="type">The type of the local variable.</param>
		/// <param name="name">A unique name for the local variable. Note that this name is also used for debugging information.</param>
		/// <param name="initIfNotNew">If <see langword="true"/>, emit IL that clears the value of the local variable if it's not new. This is more for idiot proofing. Write your code well and you won't need it.</param>
		/// <returns></returns>
		public static LocalBuilder GetSharedNamedLocal(this ILGenerator @this, Type type, string name, bool initIfNotNew = false) {
			CustomFields fields = CUSTOM_FIELDS.GetOrAdd(@this, static _ => new CustomFields());
			if (!fields.NamedLocals.TryGetValue(name, out Dictionary<Type, LocalBuilder>? locals)) {
				locals = [];
				fields.NamedLocals[name] = locals;
			}
			if (locals.TryGetValue(type, out LocalBuilder? local)) { 
				if (initIfNotNew) {
					if (type.IsValueType) {
						@this.Emit(OpCodes.Ldloca, local);
						@this.Emit(OpCodes.Initobj, type);
					} else {
						@this.Emit(OpCodes.Ldnull);
						@this.Emit(OpCodes.Stloc, local);
					}
				}
			} else {
				local = @this.DeclareLocal(type);
				locals[type] = local;
			}
			return local;
		}

		/// <summary>
		/// The same as <see cref="ILGenerator.DeclareLocal(Type)"/> and <see cref="LocalBuilder.SetLocalSymInfo(string)"/>.
		/// </summary>
		/// <param name="type">The type of data that the local variable stores.</param>
		/// <param name="name">The name of the local variable as saved in debug info.</param>
		/// <param name="pinned">If true, the local variable is pinned. This is what is done when a <see langword="fixed"/> statement is used.</param>
		/// <returns></returns>
		public static LocalBuilder DeclareNamedLocal(this ILGenerator @this, Type type, string name, bool pinned = false) {
			LocalBuilder local = @this.DeclareLocal(type, pinned);
			Type genType = @this.GetType();
			if (UNSUPPORTED_ILGEN_TYPE == null) {
				if (genType.Name == "DynamicILGenerator") {
					UNSUPPORTED_ILGEN_TYPE = genType;
				}
			}
			if (genType != UNSUPPORTED_ILGEN_TYPE) {
				local.SetLocalSymInfo(name);
			}
			return local;
		}

		/// <summary>
		/// Depending on the state of the exception stack (see <see cref="PushAutoExceptionBlock(ILGenerator)"/>), this emits either
		/// <see cref="OpCodes.Ret"/>, or <see cref="OpCodes.Stloc"/> followed by <see cref="OpCodes.Leave"/>.
		/// </summary>
		/// <param name="this"></param>
		public static void EmitAutoReturn(this ILGenerator @this) {
			CustomFields fields = CUSTOM_FIELDS.GetOrAdd(@this, static _ => new CustomFields());
			if (fields.ExceptionBlocks.TryPeek(out (Label label, LocalBuilder local) binding)) {
				@this.Emit(OpCodes.Stloc, binding.local);
				@this.Emit(OpCodes.Leave, binding.label);
			} else {
				@this.Emit(OpCodes.Ret);
			}
		}

		/// <summary>
		/// Begins a new try/catch/finally block using a stack-based system that operates in tandem with <see cref="EmitAutoReturn"/> to
		/// "return" one value (a local variable that is set before leaving the block).
		/// <para/>
		/// The type parameter of this method indicates the return value.
		/// </summary>
		/// <typeparam name="T">The type of the "return value" that is set by <see cref="EmitAutoReturn"/>.</typeparam>
		/// <param name="this"></param>
		/// <param name="returnType">The "return type" for the exception block, used by <see cref="EmitAutoReturn"/>.</param>
		public static void PushAutoExceptionBlock(this ILGenerator @this, Type returnType) {
			CustomFields fields = CUSTOM_FIELDS.GetOrAdd(@this, static _ => new CustomFields());

			LocalBuilder local = @this.DeclareNamedLocal(returnType, "autoExceptionReturnValue");
			Label label = @this.BeginExceptionBlock();
			fields.ExceptionBlocks.Push((label, local));
		}

		/// <summary>
		/// Ends the exception block entered by <see cref="PushAutoExceptionBlock"/>, and emits IL that loads the "return value" local.
		/// </summary>
		/// <param name="this"></param>
		public static void PopAutoExceptionBlockAndLoadReturn(this ILGenerator @this) {
			CustomFields fields = CUSTOM_FIELDS.GetOrAdd(@this, static _ => new CustomFields());

			(Label, LocalBuilder local) data = fields.ExceptionBlocks.Pop();
			@this.EndExceptionBlock();
			@this.Emit(OpCodes.Ldloc, data.local);
		}


		/// <summary>
		/// Creates a new <see cref="Label"/>, and the emits a jump using the provided <paramref name="jumpCode"/> to that label.
		/// The label is returned so that it can be marked later.
		/// </summary>
		/// <param name="this"></param>
		/// <param name="jumpCode"></param>
		/// <returns></returns>
		[Pure]
		public static Label EmitJump(this ILGenerator @this, OpCode jumpCode) {
			Label target = @this.DefineLabel();
			@this.Emit(jumpCode, target);
			return target;
		}

		/// <summary>
		/// Intended to be used with an inline <see langword="static"/> <see langword="delegate"/> as a convenience for inline method calls,
		/// which reduces the amount of IL that gets generated.
		/// </summary>
		/// <typeparam name="TMethod"></typeparam>
		/// <param name="this"></param>
		/// <param name="method"></param>
		public static void EmitCallStaticDelegate<TMethod>(this ILGenerator @this, TMethod method) where TMethod : Delegate {
			@this.Emit(OpCodes.Call, method.Method);
		}

		private class CustomFields {

			/// <summary>
			/// All named <see cref="LocalBuilder"/>s used for temporary locals.
			/// </summary>
			public Dictionary<string, Dictionary<Type, LocalBuilder>> NamedLocals { get; } = [];

			/// <summary>
			/// The stack of exception blocks entered by <see cref="PushAutoExceptionBlock{T}(ILGenerator)"/>.
			/// </summary>
			public Stack<(Label, LocalBuilder)> ExceptionBlocks { get; } = [];

		}
		private class BoxedBool {

			public bool value;

		}
	}

}
