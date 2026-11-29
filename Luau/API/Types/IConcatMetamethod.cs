using System;
using System.Collections.Generic;
using System.Text;

using Luau.API.Access;

namespace Luau.API.Types {

	/// <summary>
	/// An optional extension to the Luau API which allows a C# type to implement Luau's <c>__concat</c> metamethod.
	/// It is implemented automatically; when a C# type is provided to a Luau script, and that Luau script runs
	/// <c>a ^ b</c> when <c>a</c> is this instance, <see cref="Concat"/> is called. You do not need to perform any kind
	/// of special registration. This is only restricted by <see cref="MemberAccessMarshal.IsTypeAllowed(Type)"/>
	/// (if the type implementing this interface is not allowed, the operation will fail, just as it would for any
	/// other arithmetic operator).
	/// <para/>
	/// Luau has a dedicated <c>concat</c> operator, which is typically used to join strings i.e. <c>"foo".."bar"</c> 
	/// results in <c>"foobar"</c>. This operator can be overloaded, but has no analogue in C#, hence this interface.
	/// <para/>
	/// This operator is positional; the argument to concatenation is always on the right hand side.
	/// </summary>
	public interface IConcatMetamethod {

		/// <summary>
		/// Invoked when Luau encounters <c><see langword="this"/> .. <paramref name="other"/></c>. 
		/// <para/>
		/// Note that <paramref name="other"/> is always the right side of the expression, and will never
		/// appear on the left.
		/// </summary>
		/// <param name="other">The value that was on the right side of the <c>..</c> operator.</param>
		/// <returns></returns>
		public object? Concat(object? other);

	}
}
