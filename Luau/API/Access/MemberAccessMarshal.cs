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
	/// This type is responsible for managing and controlling access to C# members/types from Luau. All attempts to access the members of a type must
	/// go through the instance(s) of this class that were passed to the <see cref="LuauCSBridgeLoader"/>.
	/// <para/>
	/// Multiple instances of this type can be included in the initializer. They are queried in order, and so long as at least one of them indicates
	/// that a member is accessible, then that member will be accessible.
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
		/// This may return a <see cref="MethodInfo"/> (which will be returned verbatim), a <see cref="PropertyInfo"/> 
		/// or a <see cref="FieldInfo"/> (which will have its value read). It can also return an <see cref="EventInfo"/>, 
		/// which will automatically be wrapped into a <see cref="EventHandle"/>.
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
		/// This may return a <see cref="PropertyInfo"/> or a <see cref="FieldInfo"/> (which will have its value written to).
		/// <see cref="EventInfo"/> returns are not valid in setters, nor are <see cref="MethodInfo"/>.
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

		/*
		/// <summary>
		/// This is shimmed into every Luau adapter method and verifies that the method call is actually valid.
		/// Notably, the provided <paramref name="method"/> has been resolved from the CLR's virtual function table. This means
		/// it is <em>guaranteed</em> to be <em>the</em> method containing the code that is about to be run, precisely so.
		/// </summary>
		/// <param name="argumentType">If this is an instance method call, this is the type of the "this" parameter.</param>
		/// <param name="method">The <em>exact</em> method which contains the code that is about to be executed.</param>
		/// <returns></returns>
		public abstract bool CanMethodBeCalled(Type? argumentType, MethodBase method);
		*/

		/// <summary>
		/// Invoked as part of both Luau's <c>__index</c> method, this is used when reading from a C# type with a number or integer.
		/// String keys go to <see cref="OnMemberGet(Type, string, out RejectionReason)"/>.
		/// <para/>
		/// Note that this is intended for array-like access, so the Luau value is adjusted appropriately such that [1] in Luau is passed to C# as [0] (as
		/// these refer to the same position in the array between the two languages).
		/// </summary>
		/// <param name="declaringType">The type that is being read from or written to.</param>
		/// <param name="indexType">The type of the index, which should be an integer type.</param>
		/// <param name="rejectionReason">If this method returns <see langword="null"/>, this is why.</param>
		/// <returns></returns>
		public abstract PropertyInfo? OnIntegerGet(Type declaringType, out Type? indexType, out RejectionReason rejectionReason);

		/// <summary>
		/// Invoked as part of both Luau's <c>__newindex</c> method, this is used when writing to a C# type with a number or integer.
		/// String keys go to <see cref="OnMemberSet(Type, string, out RejectionReason)"/>.
		/// <para/>
		/// Note that this is intended for array-like access, so the Luau value is adjusted appropriately such that [1] in Luau is passed to C# as [0] (as
		/// these refer to the same position in the array between the two languages).
		/// </summary>
		/// <param name="declaringType">The type that is being read from or written to.</param>
		/// <param name="indexType">The type of the index, which should be an integer type.</param>
		/// <param name="rejectionReason">If this method returns <see langword="null"/>, this is why.</param>
		/// <returns></returns>
		public abstract PropertyInfo? OnIntegerSet(Type declaringType, out Type? indexType, out RejectionReason rejectionReason);

	}
}
