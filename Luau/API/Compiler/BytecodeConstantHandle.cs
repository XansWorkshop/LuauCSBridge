using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;

using Luau.Native;

namespace Luau.API.Compiler {
	using unsafe lua_CompileConstant = void*;

	/// <summary>
	/// An opaque struct representing a constant in Luau. This is used as part of an <see cref="OptimizedLibrary"/>'s setup
	/// and can be used to declare what kind of value a constant in a library table is, guiding the compiler.
	/// </summary>
	[StructLayout(LayoutKind.Auto, Size = 8, Pack = 8)]
	public readonly unsafe ref struct BytecodeConstantHandle {

		internal readonly lua_CompileConstant* constant;

		internal BytecodeConstantHandle(lua_CompileConstant* constant) {
			this.constant = constant;
		}

		/// <summary>
		/// Sets this constant to <c>nil</c>.
		/// </summary>
		public void SetNil() => NativeBindings.luau_set_compile_constant_nil(constant);

		/// <summary>
		/// Sets this constant to the provided <see cref="bool"/> value.
		/// </summary>
		/// <param name="value">The boolean value to assign this constant.</param>
		public void SetBoolean(bool value) => NativeBindings.luau_set_compile_constant_boolean(constant, value ? 0 : 1);

		/// <summary>
		/// Sets this constant to the provided <see cref="double"/> value.
		/// </summary>
		/// <param name="value">The boolean value to assign this constant.</param>
		public void SetNumber(double value) => NativeBindings.luau_set_compile_constant_number(constant, value);

		/// <summary>
		/// Sets this constant to the provided <see cref="long"/> value.
		/// </summary>
		/// <param name="value">The boolean value to assign this constant.</param>
		public void SetInteger(long value) => NativeBindings.luau_set_compile_constant_integer64(constant, value);

		/// <summary>
		/// Sets this constant to the provided <see cref="Vector4"/> value.
		/// </summary>
		/// <param name="value">The boolean value to assign this constant.</param>
		public void SetVector(Vector4 value) => NativeBindings.luau_set_compile_constant_vector(constant, value.X, value.Y, value.Z, value.W);

		/// <summary>
		/// Sets this constant to the provided <see cref="string"/> value.
		/// </summary>
		/// <param name="value">The string value to store.</param>
		public void SetString(string value) {
			(nuint ptr, nuint length) data = UnmanagedStringCache.GetUnmanagedIntern(value);
			NativeBindings.luau_set_compile_constant_string(constant, (byte*)data.ptr, data.length);
		}

	}

}
