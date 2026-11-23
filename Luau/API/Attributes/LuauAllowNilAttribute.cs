using System;
using System.Collections.Generic;
using System.Text;

namespace Luau.Implementation.Attributes {

	/// <summary>
	/// This indicates to the Luau translation layer that <c>nil</c> is a valid option for this parameter, in which case <see langword="default"/> will be 
	/// passed into C#. This functions for both reference types and value types.
	/// <para/>
	/// <strong>This attribute is not necessary on parameters which have a default value.</strong> If a parameter has a default value assigned to it in the
	/// method signature, <c>nil</c> indicates to the system to pass the default value as declared, rather than a literal <see langword="default"/>.
	/// <para/>
	/// When <strong>not</strong> present on a parameter, reference type parameters and value type parameters will raise a Luau error 
	/// ("expected (type), got nil"). On value types, this is alternatively bypassed by using <see cref="Nullable{T}"/>, wherein a <c>nil</c> value is 
	/// interpreted as <see langword="null"/> since it is valid and reasonably considered intentional in this scenario.
	/// </summary>
	[AttributeUsage(AttributeTargets.Parameter, AllowMultiple = false, Inherited = false)]
	public sealed class LuauAllowNilAttribute : Attribute { }
}
