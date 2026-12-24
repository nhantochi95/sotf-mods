# UI and localization

Read when: you show native interaction icons or prompts, build panels, sprites or icons, or translate item and blueprint names.

Sections: [Native interaction icons (LinkUi)](#native-interaction-icons-linkui) · [UI](#ui) · [Localization](#localization)

## Native interaction icons (LinkUi)

- `SonsUiTools.CreateLinkUi(parent, "screen.take", distance, refresh: true)` / `AddLinkUi(go, id, distance, true)` shows the game's own key icon on an object.
- Ids (from `UiManager._instance._elements`): `screen.take`, `screen.use`, `screen.open`, `screen.interact`, `screen.storageInteract`, `screen.takeAndUse`, `screen.iconOnly`, `screen.swapAmmo` (swap icon + R), `screen.shoulderTapOption`. There is no vanilla id for a plain R; a custom prompt can show any key ([below](#custom-prompts-with-text)).
- E is two actions: `Take` (press) for `screen.take`, `Open` (hold) for `screen.open`. Read the one that matches the icon.
- Change the icon: `LinkUiElement.GetUiGameObject()` → child `RawImage`s (`Icon`, `IconOutlline`) `.texture`. The element comes from a pool shared with the game: restore the texture before hiding. `screen.interact` without a texture shows a rock; native textures include `PushHandIcon`, `GrabIcon`, `DropHandIcon`.
- The vanilla prompts show only icon + key, no text. To show text, register your own prompt ([below](#custom-prompts-with-text)): that is the show-don't-tell way. `HudGui._instance.DisplayGeneralMessage(text, s, ItemUiData)` also shows text, but use it sparingly ([10](../10-quality-and-design.md)).
- If prompts never show at all, the player may have turned the GUI off: `SonsGameSettings.cfg` `Gui.Gui` false → `UiManager.IsUiActive == false`.

### Custom prompts with text

From Toni Macaroni's mods, not tested in game; the registration internals were checked in the SDK.

- Build an SUI container with a label (and room for a key glyph), e.g. `SContainer.Background(...).Size(200, 60) - SLabel.RichText("Change colour <color=#dfcd36>[scroll]</color>")`.
- **World space** (like the E prompt on an object): `SonsUiTools.RegisterCustomLinkUi(container, "mymod.use", UiElement.UiElementTransformType.Auto, maxPooled: 4)`, then `SonsUiTools.CreateLinkUi(transform, "mymod.use", 3f, refresh: true)` per object. Centre it on the object's renderer bounds; `LinkUiElement._worldSpaceOffset` moves it.
- **HUD** (like the build-mode hints): `SonsUiTools.RegisterCustom2DUi(container, "mymod.prompt")`, then show or hide it with `Sons.Gui.UiManager.SetActive("mymod.prompt", bool)`, the same call that toggles vanilla prompts such as `construction.Place` and `screen.rotate`.
- Register once, from `OnSdkInitialized`: on every `OnGameActivated` the SDK clones the template of `construction.Place` (2D) or `screen.use` (world) for each registered id and adds it to `UiManager._instance._elements`; duplicate ids are ignored *(checked in the SDK)*.
- The key glyph: `SonsSdk.InputIconManager.AddInputIcon(keybind.FullPath, parent)` adds the game's glyph for an input path (rebuild it when settings close, the key may have changed); or `Resources.FindObjectsOfTypeAll<Sons.Gui.Input.IconAssetDatabase>()` once, then `.GetIcon("<Keyboard>/escape", out _)` and instantiate it under `container.Root`.
- Don't copy his per-object `Update` that turns each shelf's prompt on and off by camera angle: that is a per-frame tick on every shelf in the world. Rely on the LinkUi's own distance, or one manager with a throttled tick ([08](../08-performance.md#performance-rules)).

## UI

- **SUI input-lock bug**: `RegisterNewPanel(id, true)` under an active parent (the default `SUI.SUIViewport`) runs `OnEnable` with the default state `Locked` and calls `InputSystem.SetState(Locked, true)`, which nothing clears: after the first close every key stays locked. Fix: register under an inactive holder, then `p.Root.SetActive(false)`, `p.Root.transform.SetParent(SUI.SUIViewport.transform, false)`, destroy the holder. Toni Macaroni's mods call `RegisterNewPanel(id, true)` plainly (then `.Active(false)`), built for loader 0.6, so the bug may depend on the loader version *(unverified)*. Keep the fix on 0.8.6.
- Menu mode with a cursor: an empty `RegisterNewPanel(id, true)` shown with `TogglePanel`. `InputSystem.SetState(Menu)` alone leaves the cursor locked. `SonsTools.MenuMode(bool)` exists too.
- `EventTrigger` swallows scroll events even without a Scroll entry: add an `EventTriggerType.Scroll` entry that forwards to `scrollRect.OnScroll(e.Cast<PointerEventData>())`.
- `GameObject.Find` misses inactive objects: keep references.
- The UI renders in **linear color space**: alpha 0.97 lets bright content shine through. Use alpha 1 for opaque panels.
- Moving elements (tooltips, spinning icons) go on their own nested `Canvas` (+ `GraphicRaycaster` if clickable), so the window doesn't rebuild every frame.
- Runtime 9-sliced sprites: fill a `Texture2D` with `SetPixels32`, `Apply(false, true)`, `Sprite.Create(tex, rect, pivot, 100, 0, SpriteMeshType.FullRect, border)`, `Image.type = Sliced`.
- Embedded PNG atlas: `<EmbeddedResource Include="Assets\icons.png" />` (name `Namespace.Assets.icons.png`), `new Texture2D(2, 2, TextureFormat.RGBA32, true)` + `ImageConversion.LoadImage(tex, bytes, true)` (needs `UnityEngine.ImageConversionModule`). Show a cell with `RawImage.uvRect`; v starts at the bottom (`y = 1 - (row + 1) * size / height`). Bleed colors into transparent pixels or mipmaps get dark halos.
- Item icons: `ItemData._uiData._icon` is a non-readable `Texture`; `Graphics.Blit` into a RenderTexture + `ReadPixels` to copy it.
- Tactipad-style world UI and grab bags: see [below](npcs.md#kelvin-virginia-grab-bags-and-the-tactipad).

### SUI idioms

How the SDK author writes SUI *(type names checked in the SDK; usage from Toni Macaroni's mods, not tested in game)*:

- Composition: the `-` operator adds children (`SContainer - SLabel - SImage`). Layout: `Vertical(spacing, "EC")`, `Grid(cols, spacing).CellSize(w, h)`, `Dock(EDockType.Fill).Margin(...)`, `FlexHeight(1)`, `PWidth`/`PHeight`, `Padding`, `Anchor(AnchorType.BottomCenter).Pivot(0.5f, 0).Position(x, y).Size(w, h)`.
- Panels: `RegisterNewPanel(id, true).BindKeyConfig(Config.ToggleKey)` (a keybind entry toggles the panel), `.OverrideSorting(200)`, `.Material(PanelBlur.GetForShade(0.35f))` (blurred backdrop), `.Background(color, EBackground.Round10)`, `SUI.GetBackgroundSprite(EBackground.ShadowPanel | Round8 | Round28)`, `Panel.Active(bool)`. Mind the input-lock bug above.
- Reactive values: `Observable<T>` (`Value`, `OnValueChanged`, `Set`, `SetNoNotify`, `RegisterAndCall`). Widgets bind to them: `SLabel.Bind(obs)`, `STextbox.Bind(obs)` (two-way), `SImage.Bind(Observable<Texture>)`, `SSlider.Range(a, b).Bind(obs)`, `SColorWheel.Bind(Observable<Color>)`, `.BindVisibility(obs)` / `BindVisibilityInverted`. Setting `obs.Value` updates the widget with no reference to it. `configEntry.ToObservable(twoWay: true)` links a setting and a widget both ways.
- Lists: build a fixed pool of cells once (8-12), each bound to a small view model of observables; filtering, search and paging only reassign the view models. Nothing is rebuilt.
- Find a child: `.Id("SearchBox")`, then `panel["SearchBox"].As<STextboxOptions>()`; `.InputFieldObject.Select()` focuses it, `.InputFieldObject.lineType = MultiLineNewline` makes it multiline.
- Slide in and out: `new PanelPosAnimator(...)` with `AnimIn(panel)` / `AnimOut(panel)`; presets `FromLeft`, `FromRight`, `FromTop`, `FromBottom`.
- Small parts: `SScrollContainer` (`.ContainerObject`), `SLabelDivider`, `SSlider.Options(SSliderOptions.VisibilityMask.Readout).Format("0.00")`, reusable button styles with `new SUI.BackgroundDefinition(color, sprite, Image.Type.Sliced)`, FontAwesome glyphs in `RichText`.

### Screen-space markers that follow bones

From Toni Macaroni's RedCensor, not tested in game. Fits nameplates and markers.

- One `ScreenSpaceOverlay` canvas (high `sortingOrder`, `DontDestroyOnLoad().HideAndDontSave()`) with a pool of pre-made `Image`s, enabled only in `ESonsScene.Game`.
- A component on each actor (added to the actor prefab, [08](../08-performance.md#pattern-change-the-prefab-not-every-instance)) finds its bones by path once in `Awake` and in `LateUpdate` places an image at `camera.WorldToScreenPoint(bone.position + bone.TransformDirection(offset))`, sized `clamp(maxSize / distance, min, max)`, shown only when the bone is in front of the camera and `LocalPlayer.CurrentView == PlayerInventory.PlayerViews.World`. Cache `Camera.main`.
- Outfits are applied after `OnEnable`: decide about the actor a second later (a short coroutine), not in `Awake`.

### Restyling the game's own menus

From Modern UI (mod 363), tested in game. Keep the game's buttons, dropdowns and fields doing the work; only change how they look, so the gamepad, the launcher and other mods that press them keep working.

- **When**: hook the moment the game enables a screen, not a poll. `InputActionMapState.OnEnable` with `name == "TitleMenu"` (title menu), `InputGamepadMenuHelper.OnEnable` (every title pop-up and sub-page), `OptionsGuiManager.OnEnable` / `CustomGameSetupGuiManager.OnEnable`, `GameServerBrowserGui.OnEnable` (servers), `LoadMenu.SetupSlots` (save slots made). Postfixes run before the frame is drawn, so the vanilla look never flashes.
- **In a world?** `LocalPlayer.IsInWorld` can be false while the pause menu is open; also check `PauseMenu.IsActive` or `LocalPlayer.Transform`, or the pause menu's settings get half-restyled.
- **Values set quietly**: the options pages fill dropdown values without firing `onValueChanged`. Read every value again when a tab opens (`OptionsGuiManager.SetActive` postfix) and once the page has faded in.
- **Stand-in options**: some dropdowns hold placeholders ("A", "B", "C" for the server browser's source) and the game writes the real text on its label; the host dialog's player count lists 8 down to 2. Show the label, not `options[value]` or a "1 / 7" count, for those.
- **Pooled list rows** (`ServerInfoGuiItem`): the game restyles nothing per row, it clones a template. Style the template once; the clones come out styled (including your added children), so per clone only record your handles. A row's buttons stay active with only their `_content` toggled: give them layout width only while shown (postfix `ApplyButtonsActiveState`), or they eat the name column.
- **Buttons shrink to their text** once the torn art (`ContentPanel/ButtonPanel`) is hidden: disable the button's and `ContentPanel`'s `HorizontalLayoutGroup` and `ContentSizeFitter`, stretch `ContentPanel`, then size the button with a `LayoutElement`.
- **Glitch text**: the hologram letters are a `HologramLetteringCanvas` child (not always a `Canvas` component): find it by transform name and deactivate it.
- **The one pop-up** (`DynamicModalDialogGui`, all title and pause confirmations): its backing `BlurredTitleScreenBackground` and its card use their own materials (a blur and `DarkGreyBackgroundTransparent`): set `material = null` before giving them plain colours. The game resets the backing's colour on every show (transparent in a world), so reapply it each time it opens.
- **Linear colour space**: UI alpha blends in linear, so 0.03-0.07 white already reads as a grey plate, and 0.97-opaque cards still let bright text behind show through. Use 1 for cards.
- **Loading screen**: the game's `TitleGui` canvas (logo that fills red, `Panel/HintPanel` tips). Its progress is `Sons.Gui.SceneLoadingIndicator` (`_image.fillAmount`, `_invert`), on a separate DDOL object `LoadingIndictor` that points at `TitleGui`'s images, so `GetComponentInParent<Canvas>` on the indicator finds nothing: use `_image.canvas.rootCanvas`. Its `OnEnable` can run before your patch; postfix `UpdateProgress` too. Which save: `GameSetupManager.GameLoadedFromSave()`, `GetSelectedSaveId()`, `GetSaveGameType()`. The tips are written in capitals.
- **Highlight one thing**: follow the input used last (mouse moved → the row under the mouse; selection moved without the mouse → the selected row), not both, or a gamepad-selected row and a hovered row light up together.

## Localization

- 16 locales: `cs de en es fi fr it ja ko pl pt ru sv tr zh zh-Hant`. Current: `LocalizationSettings.SelectedLocale?.Identifier.Code`. Look up the exact code, then `code.Split('-')[0]`, then English.
- Titles set with `LocalizationTools.ItemsTable.AddEntry` must be set again when the language changes. Keep `_name` in English.
- **Setting `LocalizationSettings.SelectedLocale` writes a PlayerPref shared by every copy of the game on the PC** (`HKCU\Software\Endnight\SonsOfTheForest\selected-locale_h3890535593`). A test that switches language must switch it back and call `PlayerPrefs.Save()`.
