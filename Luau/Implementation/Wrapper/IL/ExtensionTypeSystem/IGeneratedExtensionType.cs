using Luau.Implementation.Wrapper.TypeManagement;

namespace Luau.Implementation.Wrapper.IL.ExtensionTypeSystem {

	/// <summary>
	/// This interface is implemented by generated extension types, and provides access to a property which
	/// returns the corresponding <see cref="ExtensionTypeDeclaration"/> for a given instance. This is how
	/// type information is made available on those instances.
	/// </summary>
	internal interface IGeneratedExtensionType {

		/// <summary>
		/// The <see cref="ExtensionTypeDeclaration"/> which represents what specific kind of thing this is.
		/// </summary>
		ExtensionTypeDeclaration Type { get; }

		/// <summary>
		/// If not null, this instance is a "base hack". It was constructed off of uninitialized memory and <strong>will</strong>
		/// catastrophically break things if you do anything except calling virtual methods. This property thus contains the
		/// "real" version of this instance that is safe to use.
		/// <para/>
		/// Calling methods on this instance will always invoke the original/base behavior instead of using the overrides.
		/// </summary>
		IGeneratedExtensionType? RealInstance { get; }

		/// <summary>
		/// When called, this instantiates a new "dummy type" which is uninitialized, and used for the base hack.
		/// See <see cref="RealInstance"/>.
		/// </summary>
		/// <returns></returns>
		IGeneratedExtensionType CreateDummyBase();

	}
}
