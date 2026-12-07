module Gambol.Client.FocusView

open Browser.Dom
open Browser.Types
open Gambol.Shared
open Gambol.Shared.Paste
open Gambol.Shared.ViewModel
open Gambol.Client.JsInterop
open Gambol.Client.UpdateHelpers
open Gambol.Client.RowView.Behavior

// Focus/caret/scroll behavior after paint. Depends on RowView.Behavior for
// selection-scroll defer (cancel / flag / scrollFocusedRow).

let private pasteEventResetsCaret () =
    document.documentElement.getAttribute "data-amb-paste" = "1"

let private storedCaretUtf16 (root: HTMLElement) (caret: EditCaret) : int =
    match caret with
    | EditCaret.EndOfText ->
        let t = root.textContent
        if isNull t then 0 else t.Length
    | EditCaret.Utf16Index p -> p
    | EditCaret.LastVisualLineAtClientX _
    | EditCaret.FirstVisualLineAtClientX _ ->
        getContentEditableCaretOffset root

/// The paste event puts the caret back at the start of the added text after paint.
/// Place the stored end again once that event has finished.
let private scheduleCaretAfterPaste (pos: int) : unit =
    setTimeout
        (fun () ->
            let live = document.getElementById "edit-input"
            if isNull live then ()
            else setEditorCaret live pos)
        0
    |> ignore

/// Paste schedules the stored end of the pasted text when the edit value changed.
let private scheduleStoredPasteEnd (root: HTMLElement) (model: VM) : unit =
    match model.mode with
    | Editing (_, caret) ->
        scheduleCaretAfterPaste (storedCaretUtf16 root caret)
    | _ -> ()

/// Kept caret: the mode caret is the pre-paste caret. Schedule the paste end.
let private scheduleKeptPasteEnd (previous: VM option) (model: VM) : unit =
    let request =
        match OneLinePasteMetrics.tryOneLineRequest () with
        | Some request -> Some request
        | None ->
            match previous with
            | Some prev -> keptOneLineRequest prev model
            | None -> None
    match request with
    | Some request ->
        scheduleCaretAfterPaste (caretUtf16AfterKeptPaste model request)
    | None -> ()

let private placeEditingCaret
        (previous: VM option)
        (preserveEditCaret: bool)
        (model: VM)
        (root: HTMLElement)
        : unit =
    let alreadyFocused =
        not (isNull document.activeElement)
        && System.Object.ReferenceEquals(document.activeElement, root)
    // Re-focusing an unfocused contenteditable places the caret at start. When preserving
    // the live caret (same Editing mode ref), skip focus if we already own it.
    if not (preserveEditCaret && alreadyFocused) then
        focusPreventScroll root
    let pasteReset = pasteEventResetsCaret ()
    if not preserveEditCaret then
        match model.mode with
        | Editing (_, caret) ->
            match caret with
            | EditCaret.EndOfText ->
                let t = root.textContent
                let n = if isNull t then 0 else t.Length
                setEditorCaret root n
            | EditCaret.Utf16Index p -> setEditorCaret root p
            | EditCaret.LastVisualLineAtClientX x ->
                setEditorCaretToLastLineAtX root x
            | EditCaret.FirstVisualLineAtClientX x ->
                setEditorCarentToFirstLineAtX root x
            if pasteReset then
                scheduleStoredPasteEnd root model
        | _ -> ()
    elif pasteReset then
        scheduleKeptPasteEnd previous model

/// Edit Up/Down recreates `#edit-input`. Put scroll back, then nudge `#amb-document`
/// only when the field is outside the padded view. Do not use `scrollIntoView`.
let private focusEditingField
        (previous: VM option)
        (preserveEditCaret: bool)
        (model: VM)
        (scrollBefore: Scrollports)
        : unit =
    cancelPendingSelectionScroll ()
    deferSelectionScroll <- false
    let editEl = document.getElementById "edit-input"
    if isNull editEl then ()
    else
        let root = editEl
        restoreScrollports scrollBefore
        placeEditingCaret previous preserveEditCaret model root
        restoreScrollports scrollBefore
        scrollEditingFieldIntoView root

/// Focus the correct element after a focus-relevant transition (`ManageFocus.shouldInvoke`).
/// `previousModel` = model before this dispatch; None on full `render` (always apply caret).
/// `scrollBefore` is the document and window scroll from before this paint's row edits.
let manageFocus
        (previousModel: VM option)
        (model: VM)
        (rowByInstanceId: Map<SiteId, HTMLElement>)
        (scrollBefore: Scrollports)
        : unit =
    let preserveEditCaret = EditingCaretPreserve.shouldPreserveDomCaret previousModel model
    match model.mode with
    | CommandPalette _ | SearchDialog _ | FileSearchDialog _ | CssClassPrompt _ | RenamePrompt _ ->
        () // focus is handled by overlay renderers after the element becomes visible
    | Editing _ ->
        focusEditingField previousModel preserveEditCaret model scrollBefore
    | Selecting ->
        let hiddenInput = document.getElementById "hidden-input"
        if not (isNull hiddenInput) then
            focusPreventScroll (hiddenInput :?> HTMLInputElement)
        let focusedInstId = ManageFocus.focusedSiteId model
        // Only scroll when the focused row changed (navigation) or on a full render.
        // This prevents the wheel-scroll snap-back caused by non-navigation dispatches.
        let prevFocusedInstId =
            match previousModel with
            | None -> None  // full render — always scroll
            | Some prev -> Some (ManageFocus.focusedSiteId prev)
        if prevFocusedInstId <> Some focusedInstId then
            Map.tryFind focusedInstId rowByInstanceId
            |> Option.iter scrollFocusedRow
