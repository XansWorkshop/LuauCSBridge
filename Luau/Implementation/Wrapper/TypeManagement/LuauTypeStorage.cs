using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Metadata;
using System.Runtime.InteropServices;
using System.Text;

using Luau.API;
using Luau.API.Types;
using Luau.Native;

namespace Luau.Implementation.Wrapper.TypeManagement {

	/// <summary>
	/// This assists with the storage of C# types in Luau by providing metadata information.
	/// <para/>
	/// All of this information is stored in the <see cref="LuauState.GlobalState"/>.
	/// </summary>
	internal static class LuauTypeStorage {

		/// <summary>
		/// The name of <see cref="USERDATA_TAG_CSHARP_INSTANCE"/> for <c>typeof()</c>.
		/// </summary>
		public const string NAME_USERDATA_TAG_CSHARP_INSTANCE = "instance";

		/// <summary>
		/// The name of <see cref="USERDATA_TAG_TYPE_WRAPPER"/> for <c>typeof()</c>.
		/// </summary>
		public const string NAME_USERDATA_TAG_TYPE_WRAPPER = "type";

		/// <summary>
		/// This is the tag number assigned to userdatas which represent an <see cref="object"/> or <see langword="struct"/>.
		/// <para/>
		/// Userdatas with this tag point to a <see cref="UserdataHandle"/>.
		/// </summary>
		public const int USERDATA_TAG_CSHARP_INSTANCE = 1;

		/// <summary>
		/// This is the tag number associated with a <see cref="TypeWrapper"/>, which stores information about a static type
		/// definition, either a C# <see cref="Type"/>, or a custom Luau extension type created via the <c>:Extend()</c> method.
		/// <para/>
		/// Userdatas with this tag point to a <see cref="GCHandle"/> storing a <see cref="TypeWrapper"/>.
		/// </summary>
		public const int USERDATA_TAG_TYPE_WRAPPER = 2;

		// FUTURE XAN IMPORTANT :::::::::::::::::::::::::::::::::::::::::::::::::::::::::
		// You may look at this some time in the future and say something to yourself along the lines of
		// "Am I stupid? Why didn't I make enums into a light userdata? It's the same way C# represents them, a typed integer."
		// 
		// To which I, past Xan, remind you of the answer:
		// For equality comparisons, we need to support boxed enums (i.e. MyEnum.A == (Enum)MyEnum.A), and because these types are not
		// the same, __eq isn't invoked between them, and the example above incorrectly returns false.

	}
}
