using Luau.Implementation.Wrapper.TypeManagement;

namespace Luau.Implementation.Wrapper.IL.ExtensionTypeSystem {

	/// <summary>
	/// This interface is implemented by generated extension types, and provides access to a property which
	/// returns the corresponding <see cref="ExtensionTypeDeclaration"/> for a given instance. This is how
	/// type information is made available on those instances.
	/// </summary>
	internal interface IGeneratedExtensionType {

		ExtensionTypeDeclaration Type { get; }

	}
}
