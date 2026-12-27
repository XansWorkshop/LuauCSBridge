using System;
using System.Collections.Generic;
using System.Text;

namespace Luau.API.Attributes {

	/// <summary>
	/// This indicates to the Luau translation layer that <c>nil</c> is a valid option for this parameter. This is identical to giving the parameter
	/// a default value equal to <see langword="default"/>. Thus, <strong>this attribute is useless on parameters that have a default value.</strong>
	/// In addition, value types declared as <see cref="Nullable{T}"/> are automatically considered compatible, so there is no need to add this 
	/// attribute to nullable values either.
	/// <para/>
	/// When <strong>not</strong> present on a parameter, reference and value type parameters will raise a Luau error ("expected (type), got nil")
	/// if <c>nil</c> or no value is passed. The same is true for properties, wherein this attribute affects the parameter of the setter. On indexers,
	/// the attribute should be added to the indexer arguments directly, however if it is on the property then <em>all</em> parameters can be nil.
	/// </summary>
	[AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
	public sealed class AllowNilAttribute : Attribute { }
}
