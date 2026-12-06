---
paths:
  - "**/*.razor"
  - "**/*.razor.cs"
  - "**/*.razor.css"
  - "src/UI/Styles/**"
---

# Blazor and Tailwind

## Components

- Do work in lifecycle methods (`OnInitializedAsync`, `OnParametersSetAsync`), not constructors.
- Keep markup in `.razor`; move non-trivial logic to a `.razor.cs` code-behind or an injected service.
- Child-to-parent communication uses `EventCallback`. Call `StateHasChanged()` only when Blazor can't see the change, and
  wrap updates from timers, events or background tasks in `await InvokeAsync(StateHasChanged)`.
- Call JavaScript interop only from `OnAfterRenderAsync`, never while prerendering; guard one-time setup with
  `if (firstRender)`.
- A component that subscribes to events, starts timers or holds a `CancellationTokenSource` implements `IDisposable` or
  `IAsyncDisposable` and releases them.
- Scoped services live for the whole circuit, not one request. Never keep per-user state in a singleton.
- Don't use `HttpContext` in interactive components; read the user from `AuthenticationStateProvider` or a cascading
  `Task<AuthenticationState>`.
- Declare render modes explicitly (`@rendermode InteractiveServer`) and keep pages that don't need interactivity static.
- Reusable building blocks (card, badge, button) go in `Components/Shared/` and hold no feature logic.

## Styling

- Style with Tailwind CSS v4 utility classes; no inline `style` attributes or one-off CSS.
- Give every surface a `dark:` variant. The `dark` variant follows the OS until the visitor picks a Theme.
- Accent colours, surfaces, borders, dividers and hover fills use `accent-*` (`bg-accent-600`), never a raw hue such as
  `blue-*`, so the Palette can tint them.
- Text stays `slate-*`: secondary text is `slate-600` in Light and `slate-300` in Dark.
- Pair every `focus-visible:outline-accent-500` with `dark:focus-visible:outline-accent-300`.
- The Palette menu's panel and tiles stay slate so its swatches read true. Colours with a fixed meaning, such as the
  amber warning and badge tones, keep their hue.
