using System;
using System.Collections.Generic;
using System.Text;

namespace Luau.API.Attributes {

	/// <summary>
	/// To be used on inherited/overridden properties and methods, this can be used to restrict access to a member on a child type.
	/// <para/>
	/// This is considered highly unusual. Note that shadowed members (using the <see langword="new"/> keyword) won't inherit access, 
	/// only overrides will.
	/// </summary>
	[AttributeUsage(AttributeTargets.Property | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
	public sealed class HideOverrideFromLuauAttribute : Attribute {

		/// <summary>
		/// If set to <see langword="true"/>, access to the property's <see langword="get"/> method is retained.
		/// If it was accessible before, it will remain accessible.
		/// </summary>
		public bool RetainGetter { get; init; }

		/// <summary>
		/// If set to <see langword="true"/>, access to the property's <see langword="set"/> method is retained.
		/// If it was accessible before, it will remain accessible.
		/// </summary>
		public bool RetainSetter { get; init; }
	
	}
}
