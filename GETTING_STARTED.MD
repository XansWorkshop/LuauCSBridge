# Getting Started

This goes over both how to implement the Luau API in C#, and how to write Luau scripts.

# C# Side

## Initialize the Bridge

The first thing your program should do is set up the bridge. In Godot, where this library is meant to work, this is best done in a custom scene tree type, or in the constructor of whatever node you use for your main game class if you have that kind of design (n.b. it may be wise to check `Engine.IsEditorHint()` to prevent this from running in the Godot editor).

The basic initializer looks like this:
```cs
static void InitializeLuau() {
	// Recommended: AllowEnvironmentAccess = false
	// This disables getfenv() and setfenv(), which notably disable Luau's optimizations.
	// See: https://luau.org/performance/#importing-global-access-chains
	LuauState.AllowEnvironmentAccess = false;

	// REQUIRE BEHAVIOR:
	// The Luau/C# bridge doesn't use Luau's stock require() function in favor
	// of a C# reimplementation of the behavior. This allows you to precisely
	// control where, when, and how other programs are require()d.

	// To implement this, you must extend LuauRequireBehavior and implement the
	// abstract class. Without providing this object, require() is not available.
	LuauRequireBehavior behavior = ...;


	// ACCESS MARSHALS:
	// Access marshals are the core object(s) responsible for telling the Luau/C#
	// bridge what C# types are actually usable from Luau, and what members those
	// types have that are exposed to Luau.

	// The recommended behavior is to use the following:
	MemberAccessMarshal marshal = new MemberAccessMarshal.ByAttribute(typeof(MyTypeHere).Assembly);
	// ByAttribute allows you to use [ExposeToLuau] on types/methods/fields/properties/events,
	// and also implements [LuauExtensionType]. It handles the work of exposing and
	// caching members for you, and covers the overwhelming majority of use cases.
	// You should only make a custom implementation if you need custom behavior.

	// AS A NOTE: These "stack", in that you can have more than one at once. In this case,
	// only one marshal has to report a member as available for it to be usable in Luau, so you
	// can make dedicated marshals that handle a tiny portion of your program and layer it on top
	// of other marshals.


	// TYPE EXPOSURE:
	// The Luau/C# bridge exposes types in the form of global immutable tables
	// that have the same structure as a C# namespace (see Luau code examples below).
	// The final argument to the initializer is the name of the "root" namespace.
	// This is prepended to all types and namespaces when not null, and is mostly
	// useful if you have types in the global namespace. C# discourages this, however,
	// and so in most cases it can be null.
	const string ROOT_NAME = "global";
	// With this defined, if I expose a type at MyNamespace.Things.SomeType,
	// I access it in luau as: 
	// const SomeType = global.MyNamespace.Things.SomeType
	// If I have a type that is in no namespace, I access it as: 
	// const TypeWithNoNamespace = global.TypeWithNoNamespace

	// If ROOT_NAME is null instead, I access them as:
	// const SomeType = MyNamespace.Things.SomeType
	// -- TypeWithNoNamespace is already in the global variables,
	// 	  so I can use it right away.
	
	LuauCSBridgeLoader.Initialize(behavior, [marshal], ROOT_NAME);
}
```

## Exporting Type Definitions (Optional, Extra)

The Luau/C# bridge can also export a `*.d.luau` file for luau-lsp, which is what backs the Luau Language Server plugin for vscode.

To do this, you must run the exporter from C#. After initializing your Luau environment with the code up above, run this:

```cs
// This example writes the output to the provided StringBuilder:
StringBuilder sb = new StringBuilder();
StringWriter writer = new StringWriter(sb);
TypeFileGenerator generator = new TypeFileGenerator {
	EnglishifyNames = false // Optional, false by default
	// EnglishifyNames uses a simple display name for the generated internal types
	// rather than a random GUID. This is mostly here to help debug the type
	// generator, and may have collisions, so it's recommended you leave it false.
};
// Could also use a StreamWriter to write to a file.
generator.WriteLuauLSPTypeDefs(writer); 
```

## Using C# Types

Actually using your C# types is fully automatic. However, certain tools exist for cases where you need manual access to certain information.

### Exchanging Objects between C# / Luau

Perhaps the simplest thing to do, providing C# objects to Luau, or reading them back, is done by a pair of method calls.

```cs
void Example(LuauState state, object reference) {
	// The "Push" method is a generic method that handles both CLR types and native Lua(u) types.
	state.Push<object>(reference); // Pushes as userdata, using the custom object format. 
	// If the reference is null, it pushes nil instead.

	// Applicable primitives are pushed as their best fit Lua(u) type:
	state.Push<int>(1); // Pushes as a built-in Luau integer
	state.Push<float>(1.0f); // Pushes as a built-in Lua number
	state.Push<System.Numerics.Vector3>(...); // Pushes as a built-in Luau vector
	// Vector2, Vector3, Vector4, Quaternion, Plane, and Vector128<float> are pushed
	// as Luau vectors.

	// But perhaps most vitally, it is possible to push methods (MethodInfo, ConstructorInfo)
	// and delegates (must have a signature compatible with Action<...> or Func<...>,
	// meaning no in/out/ref parameters, no pointers, no ref structs)
	state.Push(static delegate (object someValue, int someNumber) {
		// ...
	});
	// Instance delegates and MulticastDelegate are both supported as well.


	// "TryToObject" can be used to read values back. Likewise, this
	// supports both CLR types and primitives.
	// By default, checked arithmetic is performed, so reading as something like `byte`
	// will fail if the value is <0 or >255.
	LuauType? type = state.TryToObject<T>(stackIndex, out T? value);
	if (type == null) {
		// The value could not be read as and instance or value of T.
		// This is the same as a type mismatch.
	} else {
		// When not null, it stores the type of the value that was on the Luau stack.
		// The value may be null/default though!

		// In a case where nil was stored, this will be LuauType.Nil.
		// Likewise, if the index is out of range (above the top of the stack),
		// you'll get a type of LuauType.None.
	}
}
```

### Custom C-style Closures

In cases where it is necessary, you can declare a "C Closure" style function.

```cs
// The function MUST be declared with this signature:
[UnmanagedCallersOnly]
private static unsafe int WhateverNameYouWant(void* L) {
	using LuauState state = new LuauState(L); // This state is created as a wrapper around the existing pointer.
	state.EnterLock();
	try {
		// Interact with the state here.
		return 0; // Or however many things you pushed to the stack to return.
	} finally {
		state.ExitLock();
	}
}
```

You can make this function available to Luau manually via:
```cs
unsafe {
	someState.PushCFunctionPtr(&WhateverName, nameof(WhateverName), 0);
}
```

Alternatively, you can expose the method via a `MemberAccessMarshal`. In such a case, granted the signature matches (has `[UnmanagedCallersOnly]`, accepts `void*`, returns `int`), the function will be exposed just like normal, except no automatic parameter conversion is done. You receive the pure Luau state in its most basic form, and the burden of reading values from its stack falls on you.

# Luau Side

In Luau, you reference C# types by accessing a global table. It is strongly advised that you assign a `const` variable to alias them. This is both for performance and for convenience.

```luau
-- Get the built-in CustomEvent type, alias it as just "CustomEvent".
const CustomEvent = Luau.API.Types.CustomEvent

-- To create the object, I call it:
local myEvent = CustomEvent()

-- Subscribing to an event:
local subscription = myEvent.Event:Connect(function (...)
	-- "Event" is the name of the member in C#. :Connect() is exposed on it.
end)
subscription:Disconnect() -- Unsubscribe

-- Calling methods (this is true for both static and instance methods, use ':')
myEvent:Fire(1, 2, 3, 4, 5)
```