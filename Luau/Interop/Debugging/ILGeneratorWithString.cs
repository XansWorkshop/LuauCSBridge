using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace Luau.Interop.Debugging {
	public class ILGeneratorWithString {

		private readonly List<string> _instructionsAsText = [];

		private readonly ILGenerator _original;

		/// <summary>
		/// Local variables, exposed for debugging.
		/// </summary>
		internal List<LocalBuilder> Locals { get; } = [];

		public ILGeneratorWithString(ILGenerator original) {
			_original = original;
		}

		public LocalBuilder DeclareLocal(Type localType, bool pinned = false) {
			LocalBuilder local = _original.DeclareLocal(localType, pinned);
			Locals.Add(local);
			return local;
		}

		public Label DefineLabel() => _original.DefineLabel();

		public void MarkLabel(Label label, [CallerArgumentExpression(nameof(label))] string? labelName = null) {
			_instructionsAsText.Add($"LABEL[{labelName}]:");
			_original.MarkLabel(label);
		}

		public void Emit(OpCode opcode) {
			_instructionsAsText.Add($"{opcode.Name}");
			_original.Emit(opcode);
		}

		public void Emit(OpCode opcode, byte arg) {
			_instructionsAsText.Add($"{opcode.Name} {arg}");
			_original.Emit(opcode, arg);
		}

		public void Emit(OpCode opcode, short arg) {
			_instructionsAsText.Add($"{opcode.Name} {arg}");
			_original.Emit(opcode, arg);
		}

		public void Emit(OpCode opcode, long arg) {
			_instructionsAsText.Add($"{opcode.Name} {arg}");
			_original.Emit(opcode, arg);
		}

		public void Emit(OpCode opcode, float arg) {
			_instructionsAsText.Add($"{opcode.Name} {arg}");
			_original.Emit(opcode, arg);
		}

		public void Emit(OpCode opcode, double arg) {
			_instructionsAsText.Add($"{opcode.Name} {arg}");
			_original.Emit(opcode, arg);
		}

		public void Emit(OpCode opcode, int arg) {
			_instructionsAsText.Add($"{opcode.Name} {arg}");
			_original.Emit(opcode, arg);
		}

		public void Emit(OpCode opcode, MethodInfo meth) {
			_instructionsAsText.Add($"{opcode.Name} {meth}");
			_original.Emit(opcode, meth);
		}

		public void Emit(OpCode opcode, SignatureHelper signature) {
			_instructionsAsText.Add($"{opcode.Name} {signature}");
			_original.Emit(opcode, signature);
		}

		public void Emit(OpCode opcode, ConstructorInfo con) {
			_instructionsAsText.Add($"{opcode.Name} {con}");
			_original.Emit(opcode, con);
		}

		public void Emit(OpCode opcode, Type cls) {
			_instructionsAsText.Add($"{opcode.Name} {cls}");
			_original.Emit(opcode, cls);
		}

		public void Emit(OpCode opcode, Label label, [CallerArgumentExpression(nameof(label))] string? labelName = null) {
			_instructionsAsText.Add($"{opcode.Name} {labelName}");
			_original.Emit(opcode, label);
		}

		public void Emit(OpCode opcode, FieldInfo field) {
			_instructionsAsText.Add($"{opcode.Name} {field}");
			_original.Emit(opcode, field);
		}

		public void Emit(OpCode opcode, string str) {
			_instructionsAsText.Add($"{opcode.Name} \"{str}\"");
			_original.Emit(opcode, str);
		}

		public void Emit(OpCode opcode, LocalBuilder local, [CallerArgumentExpression(nameof(local))] string? localName = null) {
			_instructionsAsText.Add($"{opcode.Name} {localName} (ID={local.LocalIndex})");
			_original.Emit(opcode, local);
		}

		public override string ToString() {
			return string.Join('\n', _instructionsAsText);
		}
	}
}
