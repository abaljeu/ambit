module Gambol.Client.AutoDownloadTimer

open Gambol.Client.JsInterop

let private editPauseTimerId = ref (None: float option)

/// Arm or re-arm a debounce timeout. Clears any previous id, stores the new one,
/// and clears the stored id when the callback fires.
let armOrRearm
    (getId: unit -> float option)
    (setId: float option -> unit)
    (delayMs: int)
    (onFire: unit -> unit)
    : unit =
    match getId () with
    | Some id -> clearTimeout id
    | None -> ()
    setId (
        Some (
            setTimeout
                (fun () ->
                    setId None
                    onFire ())
                delayMs))

/// Re-arm the edit-pause timeout. This module keeps the timeout id.
let armEditPause (delayMs: int) (onFire: unit -> unit) : unit =
    armOrRearm
        (fun () -> editPauseTimerId.Value)
        (fun id -> editPauseTimerId.Value <- id)
        delayMs
        onFire
