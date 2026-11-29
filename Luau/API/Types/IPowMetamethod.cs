using System;
using System.Collections.Generic;
using System.Text;

using Luau.API.Access;

namespace Luau.API.Types {

	/// <summary>
	/// An optional extension to the Luau API which allows a C# type to implement Luau's <c>__pow</c> metamethod.
	/// It is implemented automatically; when a C# type is provided to a Luau script, and that Luau script runs
	/// <c>a ^ b</c> when <c>a</c> is this instance, <see cref="Pow"/> is called. You do not need to perform any kind
	/// of special registration. This is only restricted by <see cref="MemberAccessMarshal.IsTypeAllowed(Type)"/>
	/// (if the type implementing this interface is not allowed, the operation will fail, just as it would for any
	/// other arithmetic operator).
	/// <para/>
	/// Luau implements the <c>^</c> operator as exponentiation (i.e. <c>2^3</c> is <c>2³</c>). This operator can be
	/// overloaded, but has no analogue in C#, hence this interface.
	/// <para/>
	/// This operator is positional; the provided argument is always on the right hand side, but is not necessarily
	/// a number!
	/// </summary>
	public interface IPowMetamethod {

		/// <summary>
		/// Invoked when Luau encounters <c><see langword="this"/> ^ <paramref name="value"/></c>. 
		/// <para/>
		/// Note that <paramref name="value"/> is always the right side of the expression, and will never
		/// appear on the left.
		/// </summary>
		/// <param name="value">The value that was on the right side of the <c>^</c> operator.</param>
		/// <returns></returns>
		public object? Pow(object? value);

	}
}
