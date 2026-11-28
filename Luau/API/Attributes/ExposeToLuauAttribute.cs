using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Runtime.CompilerServices;

using Luau.Implementation.Wrapper;
using System.Collections;
using Luau.API;
using Luau.API.Access;

namespace Luau.Implementation.Attributes {

	/// <summary>
	/// <admonition type="danger">
	/// <strong>Do NOT use this attribute to determine if a type is exposed!</strong>
	/// This attribute does expose types, yes, but it is possible for types to be manually registered as well. Use <see cref="LuauState.MemberAccessMarshals"/>.
	/// </admonition>
	/// <para/>
	/// Denotes a class or struct as one which can be sent to and received from Lua, in tandem with an instance of <see cref="MemberAccessMarshal.ByAttribute"/>
	/// which is what implements these attributes in the first place.
	/// <para/>
	/// <strong>Notes for enums:</strong> Enums decorated with this attribute will expose every named value within them. The enum <strong>must</strong>
	/// be decorated with <see cref="FlagsAttribute"/> to permit the flag comparison and bitwise methods, otherwise they won't be added to the type!
	/// </summary>
	[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Enum | AttributeTargets.Interface | AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Event | AttributeTargets.Constructor, AllowMultiple = false, Inherited = false)]
	public sealed class ExposeToLuauAttribute : Attribute {

		/// <summary>
		/// The replacement name of the member, or <see langword="null"/> to use its normal name.
		/// </summary>
		public string? NameOverride { get; }

		/// <summary>
		/// <strong>Used when this attribute is on a <see cref="PropertyInfo"/>.</strong> Ignored otherwise.
		/// <para/>
		/// If <see langword="true"/>, the getter can be used by Luau.
		/// </summary>
		/// <value>
		/// Default: <see langword="true"/>
		/// </value>
		public bool AllowPropertyGetter { get; init; } = true;

		/// <summary>
		/// By default, whether a property's setter can be used is dynamic, such that an <see langword="init"/> property can <em>not</em>
		/// be set, but a <see langword="set"/> property <em>can</em> be set.
		/// <para/>
		/// By explicitly setting this to true or false, that behavior is overridden such that when <see langword="false"/>, the setter can never be used.
		/// If <see langword="true"/>, the setter can always be used, even if it's <see langword="init"/>-only (n.b. there is no such thing as an initializer
		/// block in Luau, so <see langword="init"/> behaves exactly like <see langword="set"/> and can be called at any time, hence why it is outright restricted
		/// by default).
		/// </summary>
		/// <remarks>
		/// I think this is the only time in my 12 years of knowing C# that I have ever written a set-only property. First time for everything I suppose.
		/// </remarks>
		public bool AllowPropertySetter {
			[Obsolete("You cannot read this property; the getter is here to fulfil a C# contract.", true)]
			get => throw new NotSupportedException();
			set {
				_allowPropertySetter = value ? 1 : 0;
			}
		}

		/// <summary>
		/// Modifies how the system interprets a member.
		/// </summary>
		public Handling SpecialHandling { get; init; }

		/// <summary>
		/// <strong>Used when this attribute is on a <see cref="PropertyInfo"/>.</strong> Ignored otherwise.
		/// <para/>
		/// If this is positive, the setter can be used by Luau. If this is zero, it cannot.
		/// If this is negative, <see cref="UsesInitNotSet(PropertyInfo)"/> is used (allows <see langword="set"/>
		/// to be used by Luau, but not <see langword="init"/>).
		/// <para/>
		/// <strong>Note that once allowed, <see langword="init"/> will behave like <see langword="set"/> in that 
		/// it can be used <em>at any time!</em> There is no way to have an initializer block in Luau.</strong>
		/// </summary>
		/// <value>
		/// Default: <c>-1</c> (<see langword="true"/> for <see langword="set"/>, <see langword="false"/> for <see langword="init"/>)
		/// </value>
		private int _allowPropertySetter = -1;

		/// <inheritdoc cref="ExposeToLuauAttribute"/>
		public ExposeToLuauAttribute() { }

		/// <inheritdoc cref="ExposeToLuauAttribute"/>
		/// <param name="nameOverride">When defined, this will be the exposed name of this member in Luau.
		/// <strong>This does not work for class, struct, interface, enum declarations, nor constructors.</strong></param>
		public ExposeToLuauAttribute(string nameOverride) {
			NameOverride = nameOverride;
		}

		/// <summary>
		/// Returns the appropriate <see cref="bool"/> value given <see cref="_allowPropertySetter"/> and the given <paramref name="property"/>.
		/// </summary>
		/// <param name="property"></param>
		/// <returns></returns>
		public bool ComputeAllowPropertySetter(PropertyInfo property) {
			if (_allowPropertySetter > 0) return true;
			if (_allowPropertySetter == 0) return false;
			return !UsesInitNotSet(property);
		}

		/// <summary>
		/// Determines if the provided <see cref="PropertyInfo"/> uses a <see langword="set"/> or <see langword="init"/>
		/// </summary>
		/// <param name="property"></param>
		/// <returns></returns>
		public static bool UsesInitNotSet(PropertyInfo property) {
			MethodInfo? setter = property.SetMethod;
			if (setter == null) return false;
			return setter.ReturnParameter.GetRequiredCustomModifiers().Contains(typeof(IsExternalInit));
		}

		/// <summary>
		/// Special flags for how to handle a member.
		/// </summary>
		[Flags]
		public enum Handling {

			/// <summary>
			/// No special treatment.
			/// </summary>
			None = 0,

			/// <summary>
			/// To be used when decorating a static method which returns its declaring type. This will tell the system
			/// to treat this method as the class's constructor as far as Luau is concerned. It is intended for use where
			/// no C# constructor is suitable for use by Luau, or where multiple return values are required, so a special 
			/// supplement is necessary.
			/// </summary>
			SupplementalConstructor = 1 << 0,

			/// <summary>
			/// To be used in tandem with <see cref="SupplementalConstructor"/>. If you register <c>StaticMethod()</c>
			/// as a constructor, that method is also implicitly hidden, so that <c>YourType:StaticMethod()</c> is not valid. 
			/// This flag changes that so that both <c>YourType()</c> <em>and</em> <c>YourType:StaticMethod()</c> are valid.
			/// </summary>
			ShowMethodConstructor = 1 << 1,

		}

	}
}
