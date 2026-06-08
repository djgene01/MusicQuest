# Contributing

Thanks for taking the time to improve MusicQuest.

## Development Setup

1. Install the .NET 10 SDK.
2. Restore packages with `dotnet restore`.
3. Run the app with `dotnet run --project MusicQuest.csproj`.
4. Build before submitting changes with `dotnet build MusicQuest.sln`.

## Pull Requests

- Keep changes focused and explain the behavior change in the pull request description.
- Include screenshots or short recordings for visible UI changes.
- Do not commit `bin`, `obj`, `.vs`, user-specific project files, or publish output.
- Do not add music or cover assets unless you have redistribution rights and document the license.
- Preserve the existing Blazor component structure unless the change needs a broader refactor.

## Issues

Useful bug reports include:

- What you expected to happen.
- What actually happened.
- Browser and operating system.
- .NET SDK version from `dotnet --info`.
- Any console or server log output relevant to the failure.
