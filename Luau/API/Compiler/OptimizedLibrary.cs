using System;
using System.Collections.Generic;
using System.Text;

namespace Luau.API.Compiler {

	/// <summary>
	/// This is the base class representing an "optimized library". This is used as part of the <see cref="CompilerOptions"/>, and is used
	/// to permit Luau to implement optimizations around global library access. This is the optimization that makes code like <c>math.min(x)</c>
	/// instantaneous by understanding that <c>math.min</c> is a library function (so rather than bothering with a global lookup, then a table lookup,
	/// then a function call, it just calls the function directly and skips the lookup).
	/// <para/>
	/// Of course, these optimizations are disabled in scenarios where the environment is made unsafe. See: <see cref="LuauState.AllowEnvironmentAccess"/>,
	/// which will prevent such a possibility when disabled.
	/// <para/>
	/// Libraries must have unique names. They are accessed via this unique name (think a table in the global scope), and then have string indices
	/// for specific functions members.
	/// <para/>
	/// <strong>NOTICE:</strong> To implement such libraries, the relevant globals must be defined <em>before</em> compiling the Luau code!
	/// </summary>
	public abstract class OptimizedLibrary {

		/// <summary>
		/// The name of this library, which is the name of the table in the global scope that represents it.
		/// </summary>
		public abstract string Name { get; }

		/// <summary>
		/// If <see langword="true"/>, the table representing this library is read-only. If set to <see langword="false"/>,
		/// this library will not be optimized, because it can be modified and thus the guarantee that the library functions
		/// are correct is broken.
		/// </summary>
		public virtual bool MakeReadOnly => true;

		/// <summary>
		/// Returns the bytecode type of the member with the provided <paramref name="memberName"/>.
		/// </summary>
		/// <param name="memberName">The name of the member that is being accessed in this library.</param>
		/// <returns></returns>
		protected internal abstract BytecodeType TypeOfMember(string memberName);

		/// <summary>
		/// Used to declare the value of a constant with the provided <paramref name="memberName"/>.
		/// </summary>
		/// <param name="memberName">The name of the member that is being accessed in this library.</param>
		/// <param name="constant">A handle to the internal data which represents the constant value. Use this struct's methods to define it.</param>
		protected internal abstract void DeclareConstant(string memberName, BytecodeConstantHandle constant);

	}
}
