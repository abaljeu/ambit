namespace Gambol.Server

open System
open System.Reflection

[<RequireQualifiedAccess>]
module BuildInfo =

    let private textOrDev (text: string | null) =
        match text with
        | null -> "dev"
        | value when String.IsNullOrWhiteSpace value -> "dev"
        | value -> value

    let private assemblyInformationalVersion () =
        Assembly
            .GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()

    let private versionOrDev
        (attribute: AssemblyInformationalVersionAttribute | null) =
        match attribute with
        | null -> "dev"
        | attr -> textOrDev attr.InformationalVersion

    let programVersion =
        assemblyInformationalVersion () |> versionOrDev
