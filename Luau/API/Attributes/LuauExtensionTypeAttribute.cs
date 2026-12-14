using System;
using System.Collections.Generic;
using System.Text;

using Luau.API.Access;
using Luau.API.Types;

namespace Luau.API.Attributes {

	/// <summary>
	/// <admonition type="danger">
	/// <strong>Do NOT use this attribute to determine if a type is extendable!</strong>
	/// Use <see cref="LuauState.MemberAccessMarshals"/>. This attribute is an optional convenience layer and may not actually determine the real
	/// truth of what is exposed. This attribute exists in tandem with an instance of <see cref="MemberAccessMarshal.ByAttribute"/>.
	/// </admonition>
	/// <para/>
	/// This attribute can be used to denote the type that implements the "extension" behavior for Luau.
	/// <para/>
	/// This allows Luau to create new classes or interface implementations using a specific code pattern:
	/// <code language="luau">
	/// const CustomLuauClass = SomeClass:Extend(function (api)
	///		-- :Extend() receives a function which is given a table argument.
	///		-- This table should be populated with methods using the : syntax. These override any virtual
	///		-- methods of the same name, granted that method is both abstract/virtual *and* exposed by one or more <see cref="MemberAccessMarshal"/>s.
	///		function api:MethodOverride() 
	///			return nil -- Or whatever
	///		end
	///		function api:OtherMethodOveride()
	///			-- ...
	///		end
	///		
	///		-- Properties are registered via their getter and setter, using the C# internal name.
	///		function api:get_Property()
	///			
	///		end
	///		function api:set_Property()
	///			
	///		end
	///		
	///		-- Finally, this can return an optional "constructor". If not nil, this custom class must use
	///		-- this function to be instantiated (i.e. SomeCustomClass(...) will invoke this).
	///		return function(this, ...)
	///			-- BUT BEWARE!! WHEN CREATED FROM C#, ONLY THE FIRST ARGUMENT IS GUARANTEED TO BE PROVIDED!
	///			-- ALL ADDITIONAL ARGUMENTS ARE UNDEFINED. Depending on your API, C# <em>may</em> provide
	///			-- arguments to the Luau constructor, but these are not enforced by the system.
	///			
	///			-- Set properties of "this", which is an instance of CustomLuauClass
	///		end
	/// end)
	/// 
	/// -- The custom class can then be instantiated like any other exposed type
	/// </code>
	/// </summary>
	[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
	public sealed class LuauExtensionTypeAttribute : Attribute { }
}
