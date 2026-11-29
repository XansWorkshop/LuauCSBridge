using System;
using System.Collections.Generic;
using System.Text;

using Luau.Implementation.Metatable;

namespace Luau.API.Access {

	/// <summary>
	/// Supported operator types in use by the <see cref="OperatorExposer"/>.
	/// </summary>
	internal enum Operator {

		/// <summary>
		/// Represents the <c>&#61;&#61;</c> operator, or <c>__eq</c> in Luau.
		/// </summary>
		Equals,

		/// <summary>
		/// Here for the sake of knowledge; Luau does not support this kind of comparison, and instead modifies 
		/// the result of <see cref="Equals"/>.
		/// </summary>
		[Obsolete($"Luau does not implement an inequality comparison; it instead modifies the result of {nameof(Equals)}.")]
		Inequals = Equals,

		/// <summary>
		/// Represents the <c>&lt;</c> operator, or <c>__lt</c> in Luau.
		/// </summary>
		LessThan,

		/// <summary>
		/// Here for the sake of knowledge; Luau does not support this kind of comparison, and instead modifies 
		/// the result of <see cref="LessThan"/> or <see cref="LessEqual"/>.
		/// </summary>
		[Obsolete($"Luau does not implement a greater than comparison; it instead modifies the result of {nameof(LessThan)}.")]
		GreaterThan = LessThan,

		/// <summary>
		/// Represents the <c>&lt;&#61;</c> operator, or <c>__le</c> in Luau.
		/// </summary>
		LessEqual,

		/// <summary>
		/// Here for the sake of knowledge; Luau does not support this kind of comparison, and instead modifies 
		/// the result of <see cref="LessThan"/> or <see cref="LessEqual"/>.
		/// </summary>
		[Obsolete($"Luau does not implement a greater than or equal comparison; it instead modifies the result of {nameof(LessEqual)}.")]
		GreaterEqual = LessEqual,

		/// <summary>
		/// Represents the <c>+</c> operator, or <c>__add</c> in Luau.
		/// </summary>
		Add,

		/// <summary>
		/// Represents the <c>-</c> operator between two values (like <c>a - b</c>), or <c>__sub</c> in Luau.
		/// </summary>
		Subtract,

		/// <summary>
		/// Represents the <c>*</c> operator, or <c>__mul</c> in Luau.
		/// </summary>
		Multiply,

		/// <summary>
		/// Represents the <c>/</c> operator, or <c>__div</c> in Luau.
		/// </summary>
		Divide,

		/// <summary>
		/// Represents the <c>-</c> operator on a single value (like <c>-value</c>), or <c>__unm</c> in Luau.
		/// </summary>
		UnaryMinus,

		/// <summary>
		/// Represents the <c>%</c> operator, or <c>__mod</c> in Luau.
		/// </summary>
		Modulus,

		/// <summary>
		/// Represents both <see langword="implicit"/> <see langword="operator"/> and <see langword="explicit"/> <see langword="operator"/> casts.
		/// <para/>
		/// In Luau, casts are implemented through a custom <c>(Try)CastTo</c> method, meaning they are always explicit. This is why implicit
		/// casts are bundled in with this; there is no way to actually have an implicit cast.
		/// </summary>
		UncheckedCast,

		/// <summary>
		/// Represents <see langword="explicit"/> <see langword="operator"/> <see langword="checked"/> casts, which typically raise <see cref="OverflowException"/>
		/// when converting to or from numeric types, but in general indicate that an exception other than <see cref="InvalidCastException"/> may occur.
		/// </summary>
		CheckedCast,

		/// <summary>
		/// Not a valid operator. This is used to count the number of enumerations.
		/// </summary>
		Max

	}
}
