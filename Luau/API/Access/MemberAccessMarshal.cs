using System;
using System.Collections;
using System.Collections.Immutable;
using System.Numerics;
using System.Reflection;
using System.Text;

using Luau.API.Types;
using Luau.Implementation.Metatable;
using Luau.Native;

namespace Luau.API.Access {

	/// <summary>
	/// The system responsible for determining which members are and are not accessible from Luau, and under what names they
	/// are accessible under. This is used when a new type is encountered for the first time and its member lookup needs to be
	/// constructed.
	/// <para/>
	/// It is possible for multiple of these to be chained together. All of them are iterated through, with earlier registrations
	/// having an earlier opportunity to handle a type.
	/// </summary>
	public abstract partial class MemberAccessMarshal {

		/// <summary>
		/// This <see cref="MemberAccessMarshal"/> is always implemented no matter what, and it is always first. It is what exposes the built
		/// in types (like <see cref="EventHandle"/>) to the system.
		/// </summary>
		public static readonly MemberAccessMarshal INTERNAL_MARSHAL = new ByAttribute([typeof(MemberAccessMarshal).Assembly], true);

		/// <summary>
		/// An optional method which allows declaring additional universal members, which are the methods like <c>IsA</c>
		/// and <c>CastTo</c> that are available on all C# objects.
		/// <para/>
		/// This method accepts the <see cref="LuauState"/> running, and the key index (or, the name of the member).
		/// When an acceptable key is found, this should push zero or more values onto the Luau stack and then return the number
		/// of values that got pushed.
		/// <para/>
		/// If the key is not usable, this should return <c>-1</c> to indicate it was not applicable. It is possible to check if the
		/// value on the stack is static by using <see cref="LuauState.TryToObject{T}"/>. If the returned object is a <see cref="Type"/>,
		/// it's static.
		/// </summary>
		/// <param name="state">The <see cref="LuauState"/> that is currently running.</param>
		/// <param name="key">The name of the member to get.</param>
		/// <returns></returns>
		protected internal virtual int OnGettingUniversalMembers(LuauState state, string key) => -1;

		/// <summary>
		/// Can be used to determine if the provided <paramref name="type"/> provides any members at all. This filters out
		/// which types will invoke other methods in this marshal. If this returns false, the type is considered locked, and
		/// no metamethods work on it.
		/// </summary>
		/// <param name="type">The type being checked.</param>
		public abstract bool IsTypeAllowed(Type type);

		/// <summary>
		/// Provided with a <see cref="Type.FullName"/>, this is responsible for returning that <see cref="Type"/> from the <see cref="Assembly"/> instance(s)
		/// this <see cref="MemberAccessMarshal"/> covers. If no type is applicable, this returns <see langword="null"/>
		/// <para/>
		/// This method is used by the custom <c>require()</c> implementation when searching by namespace. The name may be any string value as it
		/// is unfiltered by the time this method is called.
		/// </summary>
		/// <param name="name">The string argument provided to <c>require</c>.</param>
		/// <returns></returns>
		public abstract Type? GetTypeByName(string name);

		/// <summary>
		/// Invoked as part of Luau's <c>__call</c> metamethod. In Luau, custom classes are represented as tables (think
		/// dictionaries). The <c>__call</c> metamethod is invoked when you try to invoke the table as if it were a function:
		/// <c>myTable()</c>. In the Luau-C# Bridge, this is used for constructors, to mimic the C syntax of stack construction:
		/// <c>MyType instance = MyType()</c>, and thus, this is used by the system to get ahold of the constructor to invoke.
		/// <para/>
		/// This should generally return a <see cref="ConstructorInfo"/>, but where desired, it may also return a <see cref="MethodInfo"/>
		/// if some special method should be used to "construct" the type instead. In general, such a static method should only ever
		/// be used if there is special handling explicitly for Luau only.
		/// </summary>
		/// <param name="declaringType">The type that is being called.</param>
		/// <param name="rejectionReason">If this method returns <see langword="null"/>, this is why.</param>
		/// <returns></returns>
		public abstract MethodBase? OnTypeConstructed(Type declaringType, out RejectionReason rejectionReason);
#if false

		/// <para/>
		/// When provided with <paramref name="argumentTypes"/>, some types are invariant (always the same regardless of value). These are:
		/// <list type="table">
		/// <item>
		/// <term><see cref="LuauType.Number"/></term>
		/// <description><see langword="typeof"/>(<see cref="double"/>)</description>
		/// </item>
		/// 
		/// <item>
		/// <term><see cref="LuauType.Integer"/></term>
		/// <description><see langword="typeof"/>(<see cref="long"/>)</description>
		/// </item>
		/// 
		/// <item>
		/// <term><see cref="LuauType.Vector"/></term>
		/// <description><see langword="typeof"/>(<see cref="Vector4"/>)</description>
		/// </item>
		/// 
		/// <item>
		/// <term><see cref="LuauType.Table"/></term>
		/// <description><see langword="typeof"/>(<see cref="StrongTableReference"/>)</description>
		/// </item>
		/// 
		/// <item>
		/// <term><see cref="LuauType.Function"/></term>
		/// <description><see langword="typeof"/>(<see cref="StrongFunctionReference"/>)</description>
		/// </item>
		/// 
		/// <item>
		/// <term><see cref="LuauType.Thread"/></term>
		/// <description><see langword="typeof"/>(<see cref="LuauState"/>)</description>
		/// </item>
		/// 
		/// <item>
		/// <term><see cref="LuauType.Buffer"/></term>
		/// <description><see langword="typeof"/>(<see cref="byte"/>[])</description>
		/// </item>
		/// 
		/// <item>
		/// <term><see cref="LuauType.Userdata"/> and <see cref="LuauType.LightUserdata"/></term>
		/// <description>The specific C# <see cref="Type"/>, or <see langword="typeof"/>(<see cref="StrongUserdataReference"/>) if the userdata has an invalid tag.</description>
		/// </item>
		/// </list>
#endif

#if ENABLE_LIMITING_ITERATORS

		/// <summary>
		/// Invoked as part of Luau's <c>__iter</c> metamethod. The <c>__iter</c> metamethod is effectively Lua's 
		/// version of implementing <see cref="IEnumerable{T}"/>. Unlike other methods of this type, due to the 
		/// relatively limited nature of enumerator conversion, this simply returns a <see langword="bool"/>
		/// indicating if the <paramref name="declaringType"/>'s <see cref="IEnumerable"/> implementation is
		/// exposed to Luau.
		/// <para/>
		/// <strong>It is strongly advised that the implementation of this method simply return <see langword="true"/>, 
		/// as enumeration is rarely a security concern or restricted API member.</strong> If the type that the enumerator
		/// returns is restricted, then iterating over it just ends up being useless anyway, so it makes little sense to
		/// worry about this.
		/// </summary>
		/// <param name="declaringType">The type that is being iterated.</param>
		/// <returns></returns>
		public abstract bool OnCheckingIteratorCompatibility(Type declaringType);

#endif

#if ENABLE_LIMITING_OPERATORS


		/// <summary>
		/// Called when any of Luau's supported operator metamethods (<c>__eq</c>, <c>__lt</c>, <c>__le</c>, <c>__add</c>, <c>__sub</c>,
		/// <c>__mul</c>, <c>__div</c>, <c>__mod</c>, and <c>__unm</c>) are searching for a suitable C# <see langword="operator"/> to 
		/// mirror. Also used when searching for a cast <see langword="operator"/> method to mirror in the built-in <c>(Try)CastTo</c>
		/// method.
		/// <para/>
		/// <strong>Danger:</strong> Equality should generally not be restricted. It is always implemented no matter what; if no operator
		/// is found, <see cref="object.Equals(object?, object?)"/> is used in its place, which may invoke <see cref="IEquatable{T}"/>
		/// implementations due to how they are usually implemented. In fact, <strong>it is strongly advised that the implementation
		/// of this method simply return <see langword="true"/>, as operators are rarely a security concern or restricted API member.</strong>
		/// <para/>
		/// <strong>Additional Note:</strong> This does not cover Luau's <c>__concat</c> and <c>__pow</c> operators because you must explicitly
		/// implement those with <see cref="IConcatMetamethod"/> and <see cref="IPowMetamethod"/>. If you want to deny access to these operations,
		/// perhaps consider <em>not</em> implementing the interfaces designed for the express and singular purpose of allowing them to be used :|
		/// </summary>
		/// <param name="operator">The static operator method. It is guaranteed to be a valid operator.</param>
		/// <param name="kind">The type of operator that this method is.</param>
		/// <returns></returns>
		public abstract bool OnCheckingOperatorCompatibility(MethodInfo @operator, Operator kind);

#error Incomplete Implementation: IEquatable<T> and IComparable<T> implementations are used as a fallback, but are not yet filtered in OperatorExposer

#endif

		/// <summary>
		/// Invoked as part of Luau's <c>__index</c> metamethod. In Lua(u), custom classes are represented as tables (think
		/// dictionaries). The <c>__index</c> metamethod is invoked when reading a key from a table. It is responsible for
		/// returning the value stored under the provided key.
		/// <para/>
		/// In the case of C#, this should return the member with the provided <paramref name="name"/>. Note that because there
		/// is no proper class structure in Lua, there is no way to know if this is for a method call, or to read the literal value,
		/// and as such it is up to the implementor to determine which <see cref="MemberInfo"/> to return based solely on the given
		/// <paramref name="name"/> as requested by Luau.
		/// <para/>
		/// This may return a <see cref="MethodInfo"/> (which will be called with no arguments), a <see cref="PropertyInfo"/> 
		/// (which will have its getter invoked with no arguments), or a <see cref="FieldInfo"/> (which will have its value read).
		/// It can also return an <see cref="EventInfo"/>, which will automatically be wrapped into a <see cref="EventHandle"/>.
		/// <para/>
		/// <strong>Enum Type Warning:</strong> Enums <strong>do not call this method</strong> and always expose every field.
		/// </summary>
		/// <remarks>
		/// <strong>Method Overloads:</strong> Due to how Lua works, method overloads are not easily possible. This is because at
		/// this point in the program, Lua is asking the class for what member exists with a given name. That's why you have to
		/// return the member. There is no context as to a function call or any arguments at this point in time.
		/// </remarks>
		/// <param name="declaringType">The type that is being indexed.</param>
		/// <param name="name">The name of the member being indexed.</param>
		/// <param name="rejectionReason">If this method returns <see langword="null"/>, this is why.</param>
		/// <returns></returns>
		public abstract MemberInfo? OnMemberGet(Type declaringType, string name, out RejectionReason rejectionReason);

		/// <summary>
		/// Invoked as part of Luau's <c>__newindex</c> metamethod. In Lua(u), custom classes are represented as tables (think
		/// dictionaries). The <c>__newindex</c> metamethod is invoked when writing a key to the table. It is responsible for
		/// returning the value stored under the provided key.
		/// <para/>
		/// In the case of C#, this should return the member with the provided <paramref name="name"/>. As part of Lua's semantics,
		/// assignments cannot be method calls, so this should ideally return a <see cref="PropertyInfo"/> or a <see cref="FieldInfo"/>.
		/// <para/>
		/// This may return a <see cref="PropertyInfo"/> (which will have its setter invoked with one argument), or a <see cref="FieldInfo"/> 
		/// (which will have its value written to).
		/// </summary>
		/// <remarks>
		/// <strong>Method Overloads:</strong> Due to how Lua works, method overloads are not easily possible. This is because at
		/// this point in the program, Lua is asking the class for what member exists with a given name. That's why you have to
		/// return the member. There is no context as to a function call or any arguments at this point in time.
		/// </remarks>
		/// <param name="declaringType">The type that is being written to.</param>
		/// <param name="name">The name of the member being assigned to.</param>
		/// <param name="rejectionReason">If this method returns <see langword="null"/>, this is why.</param>
		/// <returns></returns>
		public abstract MemberInfo? OnMemberSet(Type declaringType, string name, out RejectionReason rejectionReason);
	}
}
