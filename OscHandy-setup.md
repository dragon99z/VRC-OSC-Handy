# OSC Handy: setup

A phone you hold in one hand. You tap its touchscreen with the index finger of your other hand. Its pages show and control Spotify, Voicemeeter, the clock and speech-to-text through the VRC Handy OSC app, which runs on your PC.

## Requirements

Install these through the VRChat Creator Companion (VCC) or ALCOM before you import the package. The versions are the ones it was built with. Newer versions should also work.

| Package | Version |
|---|---|
| VRChat SDK - Avatars (`com.vrchat.avatars`) | 3.10.6 |
| VRCFury (`com.vrcfury.vrcfury`) | 1.1529.0 |
| Modular Avatar (`nadena.dev.modular-avatar`) | 1.19.2 (1.19.0 minimum) |
| NDMF (`nadena.dev.ndmf`) | 1.15.1 (installed with Modular Avatar) |
| lilToon (`jp.lilxyzw.liltoon`) | 2.4.1 |

You also need:

- Unity 2022.3.22f1 (the VRChat version).
- A humanoid avatar. The hand anchors use Modular Avatar Bone Proxy on the Humanoid Left Hand and Right Hand bones.
- The VRC Handy OSC app running on your PC, with OSC turned on in VRChat (Action Menu → Options → OSC → Enabled).

## What the package contains

Everything is in `Assets/Osc Handy/`:

- `OscHandy.prefab`: the phone. This is what goes on your avatar.
- `OscHandy_FX.controller`, `OscHandy_Gesture.controller`, `OscHandy_FX_Menu.asset`, `OscHandy_FX_Parameters.asset`: the animators, menu and parameters. The prefab uses them, so you don't add them yourself.
- `VRC_Handy.fbx`, `Materials/`, `Texture/`, `MatCaps/`: the phone model and the screen graphics.
- `Runtime/`, `Editor/`: the layout model, the OSC Handy window and the upload-time build plugin.
- `Texture/Generated/`: the page backgrounds and one picture per tile that the plugin assembles the screens from.

## Install

1. Import `OscHandy.unitypackage`.
2. Click **Tools → OSC Handy → Editor**.
3. Select your avatar in the Hierarchy (the object that has the VRC Avatar Descriptor). The window's **Avatar** field follows your selection.
4. Click **Add to avatar**.
5. Upload the avatar.

The window checks that VRCFury and Modular Avatar are installed and that the avatar is humanoid. Then it adds `OscHandy.prefab` as a direct child of the avatar root and fits the phone to the avatar's hands:

- It places the phone in each palm. It measures the palm from the hand bone and the index, middle and little finger bones, so the grip works whatever way the avatar's bones are rotated.
- It scales the phone to the size of the hand, so it stays phone-sized on small and large avatars.

If the scene has only one avatar, you can skip step 3. Pressing the button on an avatar that already has the phone fits the grip again instead of adding a second phone. To remove the phone, press Ctrl+Z right after adding it, or delete the `OscHandy` object.

If a hand has no finger bones in its Humanoid rig, the window tells you, and that hand keeps the default grip. Adjust it as described under Notes.

To add the phone by hand instead, drag `Assets/Osc Handy/OscHandy.prefab` onto your avatar root. A phone added this way keeps the default grip, which may not sit right in your avatar's hand. Press **Fit grip to hands again** afterwards.

VRCFury, Modular Avatar and the OSC Handy build plugin merge everything when you upload. You don't need to edit your own FX layer, menu or parameters. The prefab's VRCFury Full Controller does the merge:

- It adds `OscHandy_FX` to the FX layer and `OscHandy_Gesture` to the Gesture layer. At upload the plugin adds one more FX layer, `OscHandy/Layout`, that places the touch areas under the tiles. Settings > Write Defaults sets the write-defaults flag of every state the phone adds: on keeps the shipped controllers as they are, off builds converted copies in which the hand grip layers also get explicit resting values so they let go again.
- It adds the Phone menu under `Addons` in your expression menu.
- It keeps every `Handy/*` parameter at its original name (`globalParams`) so the OSC app can reach them.

## Customise

The settings live on the `OscHandyConfig` component on the `OscHandy` object, so each avatar keeps its own. Edit them in **Tools → OSC Handy → Editor**:

- **Layout**: pick a screen (the Voicemeeter strips have their own row), then drag its tiles, including the big note on the Spotify page. **Snap to grid** rounds the position to the grid size. A tile stays inside the screen. Red outlines mark tiles that overlap. **Reset page** puts the screen's tiles back.
  - **Right-click a tile** to hide or show it, reset its position, or remove it if it is your own picture. A hidden tile has no touch area. Hiding a strip's gain tile also removes its live bar.
  - **Add picture** puts your own image on the screen. Select it to set the image and its size. PNG transparency works.
  - **Own background** replaces the background of the selected screen. Use a 512 x 1064 image. Tiles still draw on top.
- **Look**: body colour, and a Plastic, Metallic or Glass finish with Metallic and Smoothness sliders. Glass is a glossy tinted body, not see-through.
- **Settings**: switch off Spotify, Voicemeeter, Time or speech to text, and choose your Voicemeeter edition:
  - Normal: 2 strips, buttons A1, B1 and Mute, and a gain slider.
  - Banana: 3 strips, buttons A1, A2, A3, B1, B2 and Mute, and a gain slider.
  - Potato: 5 strips, buttons A1 to A5, B1 to B3 and Mute, and a gain slider.
  - **Strip names**: type the names you gave your strips in Voicemeeter. An empty field keeps `Strip N`. The name shows on the Voicemeeter page tile and in the strip page header.

The layout, look and settings apply at upload. A switched-off function has no tile on Home and no touch area. Unused `Handy/*` parameters stay declared but are not synced.

## Use

Open the Action Menu and go to **Addons → Phone**:

- **Phone**: shows the phone in your hand.
- **Left Hand**: holds the phone in your left hand. With this off, the phone is in your right hand.
- **Spotify / Voicemeeter / Other**: submenus that work the same controls as the screen.

You tap the screen with the index fingertip of the hand that isn't holding the phone:

- **Home**: page tiles that open the Spotify, Voicemeeter (strips 0–4), Time and STT pages.
- **Back** returns to the previous page and **Home** returns to the home page.
- On a Voicemeeter strip page, drag along the slider to change the gain.
- The lamps and gain bars show the state that the OSC app sends back.

While the phone is out, the fingers of the holding hand are posed around it. Your other hand still makes gestures.

## Parameter cost

The phone uses 2 synced bits: `OscHandy/On` and `OscHandy/Left`. That means other players see the phone and which hand holds it. Everything else is local only:

- The touch receivers: `OscHandy/*`, local only, self only.
- The `Handy/*` OSC parameters: not synced, not saved.

Only you see what is on the screen.

## Notes

- **Adjusting the hold.** To fine-tune the phone in the hand after the tool has fitted it, move `OffsetR` (under `AnchorR`) or `OffsetL` (under `AnchorL`). The Phone's VRC Parent Constraint follows them. To change the phone's size, change the scale of `Phone`. Pressing **Fit grip to hands again** replaces these changes with the fitted values.
- **Adjusting the touch areas.** Each touch area follows its tile at upload. Its size is set on that area's VRC Contact Receiver in the prefab, so tiles dragged closer together than a touch area is wide overlap their touch areas.
- **Tile art.** Each tile picture is a file in `Texture/Generated/`. To change a tile's look, edit its picture there.
