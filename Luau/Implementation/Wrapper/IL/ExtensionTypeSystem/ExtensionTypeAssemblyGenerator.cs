using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Text;

using Luau.API;
using Luau.API.Access;
using Luau.API.Attributes;
using Luau.API.Delegates;
using Luau.API.Types;
using Luau.Implementation.Wrapper.IL.ExtensionTypeSystem;
using Luau.Implementation.Wrapper.TypeManagement;

namespace Luau.Implementation.Wrapper.IL.ExtensionTypeSystem {

	/// <summary>
	/// Responsible for generating a dummy assembly that contains all "extension types" (see <see cref="LuauExtensionTypeAttribute"/>).
	/// The types in this assembly are implemented as classes extending an extension type, where all methods are overridden and delegated
	/// out to <see cref="Action"/> or <see cref="Func{TResult}"/> overloads.
	/// </summary>
	internal static class ExtensionTypeAssemblyGenerator {

		/// <summary>
		/// The generated assembly, set only when calling <see cref="FinishExtensionTypeGeneration"/>
		/// </summary>
		[AllowNull] public static Assembly GeneratedAssembly { get; private set; }

		[AllowNull] private static FrozenDictionary<Type, ConstructorInfo> _constructors;

		[AllowNull] private static FrozenSet<Type> _generatedTypes;

		[AllowNull] private static readonly Dictionary<Type, HashSet<string>> SAFE_VIRTUAL_MEMBERS = [];

		private static readonly List<TypeBuilder> PENDING_TYPES = [];

		private static PersistedAssemblyBuilder ASSEMBLY {
			get {
				if (field == null) {
					CustomAttributeBuilder ignoresAccessChecksTo = new CustomAttributeBuilder
					(
						typeof(IgnoresAccessChecksToAttribute).GetConstructor([typeof(string)])!,
						[typeof(ExtensionTypeAssemblyGenerator).Assembly.GetName().Name]
					);
					field = new PersistedAssemblyBuilder(new AssemblyName("LuauProceduralExtensionTypes"), typeof(object).Assembly, [ignoresAccessChecksTo]);
				}
				return field;
			}
		}

		private static readonly ModuleBuilder MODULE = ASSEMBLY.DefineDynamicModule("LuauProceduralExtensionTypes");

		private static readonly MethodInfo EXTENSION_TYPE_GET_TYPE = typeof(IGeneratedExtensionType).GetProperty(nameof(IGeneratedExtensionType.Type), BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!.GetMethod!;

		private static readonly MethodInfo EXTENSION_TYPE_GET_REAL_INSTANCE = typeof(IGeneratedExtensionType).GetProperty(nameof(IGeneratedExtensionType.RealInstance), BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!.GetMethod!;

		private static readonly MethodInfo EXTENSION_TYPE_CREATE_DUMMY_BASE = typeof(IGeneratedExtensionType).GetMethod(nameof(IGeneratedExtensionType.CreateDummyBase), BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!;

		private static readonly MethodInfo CREATE_CONSTRUCTOR_DELEGATE = typeof(ExtensionTypeDeclaration).GetMethod(nameof(ExtensionTypeDeclaration.CreateConstructorDelegate), 1, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, [])!;

		private static readonly ConstructorInfo NOT_IMPLEMENTED = typeof(NotImplementedException).GetConstructor([typeof(string)])!;

		/// <summary>
		/// Provided with a base type's constructor, this generates an extension type.
		/// </summary>
		/// <param name="baseCtor">The constructor of the base type to generate from.</param>
		/// <exception cref="InvalidOperationException"></exception>
		public static void GenerateExtensionTypeFor(ConstructorInfo baseCtor) {
			Type @base = baseCtor.DeclaringType!;
			Type[] baseCtorParameters = baseCtor.GetParameters().Select(static parameter => parameter.ParameterType).ToArray();
			Type[] newParameters = baseCtorParameters.Prepend(typeof(ExtensionTypeDeclaration)).ToArray();

			// Collect overridable methods:
			IEnumerable<MethodInfo> suitableMethods = @base.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
			suitableMethods = suitableMethods.Where(static method => method.IsAbstract);
			IEnumerable<(MethodInfo, string)> methodsWithNames = suitableMethods.Select(static method => (method, method.Name));
			foreach (MemberAccessMarshal marshal in LuauState.MemberAccessMarshals) {
				methodsWithNames = methodsWithNames.Concat(marshal.GetAcceptableVirtualMethods(@base).Where(static method => !method.method.IsAbstract));
			}

			// Make type:
			TypeBuilder extensionType = MODULE.DefineType($"<{@base.Name}>__LuauExtension", TypeAttributes.Sealed, @base);
			extensionType.AddInterfaceImplementation(typeof(IGeneratedExtensionType));

			// Make constructor.
			ConstructorBuilder extensionTypeCtor = extensionType.DefineConstructor(MethodAttributes.PrivateScope, CallingConventions.HasThis, newParameters);

			// Cursed constructor provides access to base methods.
			ConstructorBuilder cursedConstructor = extensionType.DefineConstructor(MethodAttributes.PrivateScope, CallingConventions.HasThis, [typeof(ExtensionTypeDeclaration), @base]);

			// Make field to store declaration.
			FieldBuilder instanceTypeStorage = extensionType.DefineField("extensionTypeDeclaration", typeof(ExtensionTypeDeclaration), FieldAttributes.PrivateScope | FieldAttributes.InitOnly);

			// Make field to store declaration.
			FieldBuilder parentInstance = extensionType.DefineField("baseInvocationSelf", @base, FieldAttributes.PrivateScope | FieldAttributes.InitOnly);
			parentInstance.SetCustomAttribute(new CustomAttributeBuilder(typeof(AllowNilAttribute).GetConstructor([])!, []));

			// Make method for interface implementation.
			MethodBuilder getType = extensionType.DefineMethod("get_Type", MethodAttributes.SpecialName | MethodAttributes.Virtual, typeof(ExtensionTypeDeclaration), null);
			ILGenerator il = getType.GetILGenerator();
			il.Emit(OpCodes.Ldarg_0);
			il.Emit(OpCodes.Ldfld, instanceTypeStorage);
			il.Emit(OpCodes.Ret);
			extensionType.DefineMethodOverride(getType, EXTENSION_TYPE_GET_TYPE);

			// Make method for interface implementation.
			MethodBuilder isBaseHack = extensionType.DefineMethod("get_RealInstance", MethodAttributes.SpecialName | MethodAttributes.Virtual, typeof(IGeneratedExtensionType), null);
			il = isBaseHack.GetILGenerator();
			il.Emit(OpCodes.Ldarg_0);
			il.Emit(OpCodes.Ldfld, parentInstance);
			il.Emit(OpCodes.Ret);
			extensionType.DefineMethodOverride(isBaseHack, EXTENSION_TYPE_GET_REAL_INSTANCE);

			// Make method for interface implementation.
			MethodBuilder createDummyBase = extensionType.DefineMethod("CreateDummyBase", MethodAttributes.SpecialName | MethodAttributes.Virtual, typeof(IGeneratedExtensionType), null);
			il = createDummyBase.GetILGenerator();
			il.Emit(OpCodes.Ldarg_0);
			il.Emit(OpCodes.Ldfld, instanceTypeStorage);
			il.Emit(OpCodes.Ldarg_0);
			il.Emit(OpCodes.Newobj, cursedConstructor);
			il.Emit(OpCodes.Ret);
			extensionType.DefineMethodOverride(createDummyBase, EXTENSION_TYPE_CREATE_DUMMY_BASE);

			// Initialize the constructor by calling the base.
			ILGenerator ctorIL = extensionTypeCtor.GetILGenerator();
			int length = baseCtorParameters.Length + 1;
			for (int i = 0; i <= length; i++) {
				if (i == 1) continue;
				ctorIL.Emit(OpCodes.Ldarg, i);
			}
			ctorIL.Emit(OpCodes.Call, baseCtor);

			// And then set extensionTypeDeclaration
			ctorIL.Emit(OpCodes.Ldarg_0);   // this
			ctorIL.Emit(OpCodes.Ldarg_1);   // ExtensionTypeDeclaration
			ctorIL.Emit(OpCodes.Stfld, instanceTypeStorage);

			// Capture all of the declared Luau functions
			int ordinal = 0;
			HashSet<string> names = [];
			foreach ((MethodInfo method, string name) in methodsWithNames) {
				names.Add(name);
				GenerateMethodOverride(extensionType, method, name, ctorIL, parentInstance, ref ordinal);
			}
			SAFE_VIRTUAL_MEMBERS[@base] = names;

			// And lastly, call the parent constructor.
			Type[] luauCtorParameters = baseCtorParameters.Prepend(@base).ToArray();
			Type callDelegate = Expression.GetActionType(luauCtorParameters);
			LocalBuilder callback = ctorIL.DeclareNamedLocal(callDelegate, "ctor");

			ctorIL.Emit(OpCodes.Ldarg_1);
			ctorIL.Emit(OpCodes.Call, CREATE_CONSTRUCTOR_DELEGATE.MakeGenericMethod(callDelegate));
			ctorIL.Emit(OpCodes.Stloc, callback);
			ctorIL.Emit(OpCodes.Ldloc, callback);
			Label ctorIsNull = ctorIL.EmitJump(OpCodes.Brfalse);

			ctorIL.Emit(OpCodes.Ldloc, callback);
			for (int i = 0; i <= length; i++) {
				if (i == 1) continue;
				ctorIL.Emit(OpCodes.Ldarg, i);
			}
			ctorIL.Emit(OpCodes.Call, callDelegate.GetMethod("Invoke", BindingFlags.Public | BindingFlags.Instance, luauCtorParameters)!);

			ctorIL.MarkLabel(ctorIsNull);
			ctorIL.Emit(OpCodes.Ret);

			ILGenerator cursedCtorIL = cursedConstructor.GetILGenerator();
			cursedCtorIL.Emit(OpCodes.Ldarg_0);
			cursedCtorIL.Emit(OpCodes.Ldarg_1);
			cursedCtorIL.Emit(OpCodes.Stfld, instanceTypeStorage);
			cursedCtorIL.Emit(OpCodes.Ldarg_0);
			cursedCtorIL.Emit(OpCodes.Ldarg_2);
			cursedCtorIL.Emit(OpCodes.Stfld, parentInstance);
			cursedCtorIL.Emit(OpCodes.Ret);

			PENDING_TYPES.Add(extensionType);
		}

		/// <summary>
		/// Provided with the <see cref="Type"/> being extended, this returns the <see cref="ConstructorInfo"/> for the extension type.
		/// This constructor has the same parameters as its outer constructor, with an <see cref="ExtensionTypeDeclaration"/> tacked on
		/// as the first argument.
		/// </summary>
		/// <param name="extending">The type that has been extended by Luau.</param>
		/// <returns></returns>
		public static ConstructorInfo? GetCtorOrNull(Type extending) {
			_ = _constructors.TryGetValue(extending, out ConstructorInfo? ctor);
			return ctor;
		}

		/// <summary>
		/// Provided with the extendable type and the name of a member (as it is addressed by Luau), this returns whether that member
		/// is a "safe virtual call", which means it is acceptable for use on a dummy base instance.
		/// </summary>
		/// <param name="extending">The type that has been extended by Luau.</param>
		/// <param name="name">The name of the member being referenced.</param>
		/// <returns></returns>
		public static bool IsSafeVirtualCall(Type extending, string name) {
			if (SAFE_VIRTUAL_MEMBERS.TryGetValue(extending, out HashSet<string>? names)) {
				return names.Contains(name);
			}
			return false;
		}

		public static void FinishExtensionTypeGeneration() {
			foreach (TypeBuilder builder in PENDING_TYPES) {
				_ = builder.CreateType();
			}

			using MemoryStream mstr = new MemoryStream();
			ASSEMBLY.Save(mstr);
#if DEBUG
			using FileStream fs = File.OpenWrite("./LuauProceduralExtensionTypes.dll");
			mstr.Position = 0;
			mstr.CopyTo(fs);
#endif
			mstr.Position = 0;
			AssemblyLoadContext.Default.Resolving += OnResolving;
			GeneratedAssembly = AssemblyLoadContext.Default.LoadFromStream(mstr);

			Dictionary<Type, ConstructorInfo> ctors = [];
			HashSet<Type> types = [];
			foreach (Type type in GeneratedAssembly.GetTypes()) {
				// TODO: A better way than this.
				if (type.Name.StartsWith('<') && type.Name.EndsWith(">__LuauExtension")) {
					ctors[type.BaseType!] = type.GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance).First();
				}
				types.Add(type);
			}
			_constructors = ctors.ToFrozenDictionary();
			_generatedTypes = types.ToFrozenSet();
			AssemblyLoadContext.Default.Resolving -= OnResolving;

		}

		private static Assembly? OnResolving(AssemblyLoadContext arg1, AssemblyName arg2) {
			Assembly self = typeof(ExtensionTypeAssemblyGenerator).Assembly;
			if (arg2.FullName == self.FullName) {
				return self;
			}
			return null;
		}

		/// <summary>
		/// Declares the delegate field and override method for the provided overridable Luau function from the base type.
		/// </summary>
		/// <param name="type">The generated extension type.</param>
		/// <param name="parentMethod">The method declared on the base type being extended.</param>
		/// <param name="name">The name of the method as overridden by an <see cref="ExposeToLuauAttribute"/> or otherwise custom method returner.</param>
		/// <param name="constructor">The <see cref="ILGenerator"/> of the constructor to the <paramref name="type"/>.</param>
		/// <param name="parentInstance">The field which stores the "parent instance". If not null, the method should short circuit and invoke base on the value of this field.</param>
		/// <param name="ordinal">An ordinal used to make unique names.</param>
		private static void GenerateMethodOverride(TypeBuilder type, MethodInfo parentMethod, string name, ILGenerator constructor, FieldInfo parentInstance, ref int ordinal) {

			// Each method is associated with a field storing a delegate which is a representation of a Luau function.
			Type delegateType = DelegateAccessor.TryCreateActionOrFunc(parentMethod);
			FieldBuilder delegateStorage = type.DefineField($"<{name}>__LuauFunction_{ordinal++}", delegateType, FieldAttributes.PrivateScope);
			MethodInfo invoke = delegateType.GetMethod("Invoke", BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)!;

			// Our implementation will be a sealed, private-scope instance method which reuses the vtable slot
			// (which are all default, save for the Final flag used to make it sealed)
			MethodAttributes attributes = MethodAttributes.Virtual | MethodAttributes.ReuseSlot | MethodAttributes.HideBySig;
			attributes |= (parentMethod.Attributes & MethodAttributes.MemberAccessMask);
			Type[] methodParameters = parentMethod.GetParameters().Select(static parameter => parameter.ParameterType).ToArray();
			MethodBuilder implementation = type.DefineMethod(parentMethod.Name, attributes, parentMethod.ReturnType, methodParameters);
			type.DefineMethodOverride(implementation, parentMethod);

			ILGenerator il = implementation.GetILGenerator();
			int parameterCount = parentMethod.GetParameters().Length;

			il.Emit(OpCodes.Ldarg_0);
			il.Emit(OpCodes.Ldfld, parentInstance);
			Label isNotParentInstance = il.EmitJump(OpCodes.Brfalse);

			// In this case, we need to do the parent call hack.
			for (int i = 0; i <= parameterCount; i++) {
				// Use <= because there is a "this" parameter...
				il.Emit(OpCodes.Ldarg, i);
				if (i == 0) {
					// Use arg0 to load the parentInstance field, replacing "this".
					il.Emit(OpCodes.Ldfld, parentInstance);
				}
			}
			il.Emit(OpCodes.Call, parentMethod);
			il.Emit(OpCodes.Ret);
			// Parent instance hack done. Carry on.

			il.MarkLabel(isNotParentInstance);
			il.Emit(OpCodes.Ldarg_0);
			il.Emit(OpCodes.Ldfld, delegateStorage);
			Label noField = il.EmitJump(OpCodes.Brfalse);

			// At this point, the delegate field exists.
			il.Emit(OpCodes.Ldarg_0);
			il.Emit(OpCodes.Ldfld, delegateStorage);
			for (int i = 0; i <= parameterCount; i++) {
				// Use <= because there is a "this" parameter...
				il.Emit(OpCodes.Ldarg, i);
			}
			il.Emit(OpCodes.Call, invoke);
			il.Emit(OpCodes.Ret);

			// At this point, it does not exist, so we must invoke the base method.
			il.MarkLabel(noField);
			// Unlesss......
			if (parentMethod.IsAbstract) {
				il.Emit(OpCodes.Ldstr, $"Failed to call '{parentMethod.Name}' (exposed to Luau as '{name}') - Abstract method has not been implemented in Luau.");
				il.Emit(OpCodes.Newobj, NOT_IMPLEMENTED);
				il.Emit(OpCodes.Throw);
			} else {
				for (int i = 0; i <= parameterCount; i++) {
					// Use <= because there is a "this" parameter...
					il.Emit(OpCodes.Ldarg, i);
				}
				il.Emit(OpCodes.Call, parentMethod);
				il.Emit(OpCodes.Ret);
			}

			// And finally add code to the constructor to set that field.
			constructor.Emit(OpCodes.Ldarg_1);                                  // ExtensionTypeDeclaration (shimmed first argument)
			constructor.Emit(OpCodes.Ldarg_0);                                  // this
			constructor.Emit(OpCodes.Ldstr, name);                              // name
			constructor.Emit(OpCodes.Ldtoken, delegateStorage);                 // field
			constructor.Emit(OpCodes.Ldc_I4, parentMethod.IsAbstract ? 1 : 0);  // required
			constructor.Emit(OpCodes.Call, ExtensionTypeDeclaration.STORE_DELEGATE_HELPER);
		}

	}
}

#pragma warning disable IDE0130
namespace System.Runtime.CompilerServices {

	/// <summary>
	/// Reimplementation of the compiled <see cref="IgnoresAccessChecksToAttribute"/> which is used by the <see cref="ExtensionTypeAssemblyGenerator"/>.
	/// </summary>
	[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
	public sealed class IgnoresAccessChecksToAttribute : Attribute {

		/// <nodoc/>
		public IgnoresAccessChecksToAttribute(string assemblyName) {
			AssemblyName = assemblyName;
		}

		/// <nodoc/>
		public string AssemblyName { get; }
	}
}
#pragma warning restore IDE0130