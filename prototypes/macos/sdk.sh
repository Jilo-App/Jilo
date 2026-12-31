# Shared SDK selection for the macOS prototype scripts. Source from prototypes/macos.
local_tools="${PWD:h:h}/.tools"
if [[ -x "$local_tools/dotnet/dotnet" ]]; then
    export DOTNET_ROOT="$local_tools/dotnet"
    export PATH="$DOTNET_ROOT:$PATH"
    export NUGET_PACKAGES="${NUGET_PACKAGES:-$local_tools/nuget}"
    export DOTNET_CLI_HOME="${DOTNET_CLI_HOME:-$local_tools/home}"
    export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 AVALONIA_TELEMETRY_OPTOUT=1
fi

if ! command -v dotnet >/dev/null; then
    print -u2 "Install the .NET 10 SDK and put dotnet on PATH, or install it in .tools/dotnet."
    return 1
fi
