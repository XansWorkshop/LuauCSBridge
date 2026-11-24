using System;
using System.Collections.Generic;
using System.Text;

namespace Luau.API.Types {

	/// <summary>
	/// An optional extension to the Luau API which allows a C# type to implement Luau's <c>__pow</c> metamethod.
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
