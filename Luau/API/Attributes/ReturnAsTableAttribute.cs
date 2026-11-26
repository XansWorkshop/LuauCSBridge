using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;

namespace Luau.API.Attributes {

	/// <summary>
	/// This attribute can be added to methods that return some type implementing <see cref="IEnumerable"/> to indicate that the
	/// return value should be extracted into a Luau <c>table</c>, rather than returning the literal object itself.
	/// </summary>
	[AttributeUsage(AttributeTargets.ReturnValue, AllowMultiple = false, Inherited = true)]
	public sealed class ReturnAsTableAttribute : Attribute { }
}
