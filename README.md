# Casualties: Unknown - Ollama Agent v2.2

Targets **Casualties: Unknown v7.0.1 (demo)**; works with or without **Casualties Together**, including MP 5.0.2 and the legacy `KrokoshaCasualtiesMP` API.
Build: `dotnet build -c Release -p:GamePath="<your game folder>"` in this folder (other ways to set the game folder are listed at the top of `CasualtiesOllamaMod2.csproj`). The result is `CasualtiesOllamaMod2.dll`; delete any older `CasualtiesOllamaMod*.dll` from `BepInEx\plugins` first.
Multiplayer integration uses runtime reflection for player information, chat reading/replies, and carry/piggyback actions, so the MP mod remains optional.
Hotkeys (default, can be changed in the Control tab): F8 panel | F9 start/stop AI | F10 emergency stop | F7 pointer tool. The panel can be resized by dragging the `//` corner.

## v2.2 changes (review against the game's v7.0.1 code)
| Area | What changed |
|---|---|
| Thinking models | The `<think>...</think>` filter was broken (it never matched), so reasoning text could break the JSON reply. Fixed, and a reply whose opening `<think>` tag is missing is cleaned too. |
| Model tab | The Ollama / OpenAI-compatible switch now shows the right choice and can switch back to Ollama. Switching reloads the model list. New **Test connection** button (checks the server, the key and the chosen model). Ollama-only settings (context window, thinking mode, keep-alive) are hidden in OpenAI mode; OpenAI mode has an optional **JSON-only replies** switch. Newer OpenAI models that refuse `max_tokens` are retried with `max_completion_tokens`. |
| Pause while thinking | The game's pause handler set the time scale back to 1 every frame, so the "pause" did not reliably hold. It is now enforced after the game's own update. While the pause menu is open the AI does not act or call the LLM. |
| Human input | "Ignore my keyboard/mouse" no longer blocks Esc (pause menu), the wound view and the inventory key. |
| Hotkeys | Rebind them in the Control tab (click, press a key). The window title and pointer banner show the real keys. |
| Wound treatment | `relocate` now plays the game's own dislocation minigame: each push costs the same pain the game charges a player, and it stops above 75 pain. Bare-hand `pull_shrapnel` pulls carefully like a careful player (the game only hurts when the grip slips). Wrench relocation through `apply` is played too. `remove limb` and treatments respect the game's "busy" state. |
| Crafting | Crafts exactly once (a UI refresh error can no longer cause a second craft that uses up more ingredients). |
| Journal | A failed or empty summary no longer wipes the journal and is not retried every turn (it waits a few turns; the turn list cannot grow forever). |
| Memory switches | With long-term memory off, lessons and player notes are no longer sent to the AI. |
| Chat | Names are matched as whole words ("Bot" no longer matches "bottle"). The AI is told when its chat message was throttled or not allowed. |
| Respawn | Optional: start the AI again by itself when a new character spawns after a death (Control tab). |
| Saving | Settings and memory files are written crash-safely; an unreadable file is kept as `*.bad` instead of being overwritten with defaults. |
| Speed | The ASCII map is only built when it is sent; whole-scene searches for traps and creatures are cached for 3 s. |
| Prompt | Duplicate action descriptions merged into one clean list (fewer tokens every turn). |
| Build | The game folder is no longer hard-coded in the project file; a clear error says what to do if it is wrong. The out-of-date prebuilt DLL was removed from the repository (build it yourself or use a release). |

## v2.1 changes (from your bug report)
| # | Item | What changed |
|---|---|---|
| 1 | World objects | New `WORLD OBJECTS` section (O#): crates, buttons, plants, trees... with health, USABLE flag + prompt text, range and line of sight. New `interact` action (sends the same "OnUse" the game sends when you click). Damage/harvest = aim + attack on an O#. |
| 2 | Shrapnel by hand | `pull_shrapnel` now starts the game's own shrapnel minigame and plays it (pain/bleeding cost like bare hands). Tweezers via `apply` use the same driver. |
| 2.1 | Things on the body | `WEARING` (W#) lists clothes; `ATTACHED TO YOUR LIMBS` lists splints/tourniquets. `remove` takes a splint/tourniquet off a limb or takes clothing off (into the inventory). |
| 3 | Bags | `BAG CONTENTS` shows what is inside each bag (held, worn or on the ground). `store` (item -> bag) and `take` (content # -> inventory). |
| 4 | Liquids | The liquid you are in is named in STATUS (groundwater, lumalgae, oil...), and `VISION` lists the liquids near you. |
| 5 | Short-term memory | Journal + recent turns are saved in the memory profile (`state.json`) and survive restarts and new lives (toggle: "Save short-term memory"). The death analysis is added to the journal. |
| 6 | Bandages | Applied until the bleeding stops AND the item is used up if little is left (no 1% scraps). |
| 7 | Defibrillators | STATUS shows irregular rhythm / cardiac arrest. `apply` an AED or manual defibrillator to the chest limb (L1); both minigames are played for you (manual: sets the charge to match the fibrillation and shocks until normal, max 4). |
| 8 | Getting on top of ledges | New `mount` action: full-height jump, kick off the wall, keep pushing toward the wall so it lands ON the ledge. Measures the wall height first and refuses if it is too high. |
| 9 / 9.1 | Ropes | New `climb`: walks to the rope, jumps to grab it, climbs up/down, can climb to a target's height (player/pointer/object) and leap off toward it, or exit left/right at the top. Auto-grab: the rope is grabbed the instant it is in reach (also while falling past it). |
| 10 | Clothing | See 2.1 (`remove target W#`). |
| 11 / 11.1 | Tools & batteries | `combine slot -> slot2`: tool on a device removes the battery, battery on a device inserts it, items into bags, stackable items together (the game's own drag-and-drop rules). |
| QoL 1 | Carry / piggyback | `piggyback P#` (climb on a player), `carry P#` (put a player on your back), `dismount`, `drop_carried`; the observation says who is on whose back. Needs the multiplayer mod; the game's own rules (distance, standing, stack limit) apply and the result text says why a request is refused. |
| QoL 2 | Path finding | `walk_to` / `follow` plan routes with A* over the real terrain: walking, steps, jumps over gaps and onto ledges (arcs simulated with your jump speed and gravity), drops, and crawl spaces. Falls back to the simple walker if no route exists. |
| QoL 3 | Auto-crouch | Toggle in Control tab: crouches by itself when a 1-block-high tunnel is ahead (and the planner treats such tunnels as passable). |
| QoL 4 | Notes about players | The AI can write `note_player` + `note`; saved per memory profile and shown next to that player's name. Editable in the Memory tab. |
| QoL 5 | Resizable menu | Drag the `//` corner. The tab content scrolls inside the window. |
| QoL 6 | Better vision | Senses tab: "compact text" (default) = 8 rays + what the floor does to the left/right (walls with height, pits, gaps, low tunnels) + which spots you can reach by walking/jumping/dropping + nearby liquids. ASCII picture is still available ("ASCII" or "both"). |
| QoL 7 | Line of sight | Players and world objects show `LOS clear / blocked by terrain` (creatures already did). |

## OpenAI-compatible API (not just Ollama)

The Model tab now has an **“API the server speaks”** switch: **Ollama** (default) or **OpenAI-compatible**. Flip it to **OpenAI-compatible** and paste the base URL of any OpenAI-style endpoint into the same URL box — e.g. `http://localhost:1234` (llama.cpp / LM Studio) or `https://openrouter.ai/api/v1`. You don't need to add `/v1`; it is appended automatically (and not doubled if you type it). Put your API key in the API key box if the service needs one (sent as a `Bearer` token). Everything else — model picker, rate limits, memory, scales, prompts — works exactly the same. The key difference under the hood: it POSTs to `/v1/chat/completions` (reading `choices[0].message.content` + `usage`) instead of Ollama's `/api/chat`, and sends `max_tokens` instead of `num_predict`. The reply is still parsed with the same JSON extractor, so structured action output keeps working.

## Things to watch (built and checked against the game's code, but not played in-game)
- Pause while thinking: check that the world really stands still while the panel says "Thinking...".
- `relocate` drives the relocation minigame by pushing the bone toward its socket through the minigame's private fields; if the game changes them the result text says "not supported".
- `interact` sends `OnUse` to the object like the game does; if some object type needs another message, tell me which one.
- The AED driver positions the pads and presses the shock button by writing the minigame's private fields; if the game changes them the result text will say "treatment failed".
- Path planning is bounded (about 28 blocks sideways, 16 vertically). Far targets: it walks as far as the best partial route goes, then re-plans.
- Carry/piggyback depend on the multiplayer rules (`AlwaysAllowCarry`, stack limit).
