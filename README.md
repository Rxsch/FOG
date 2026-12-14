# 🎮 FOG

> A first-person psychological horror game developed for **CAP 4053 – AI for Game Programming** at the **University of Central Florida**.

## 📖 About

FOG follows Miles Norman through unsettling environments shaped by his memories, guilt, and fears. Beginning in a hospital bedroom, the story unfolds through environmental clues, personal belongings, and scripted events.

Players explore a carnival, a school, and an asylum, solving puzzles and surviving encounters with enemies that react to their movements and attention. Each location reveals another part of Miles's story.

The game combines exploration, environmental storytelling, atmospheric audio, and multiple enemy AI behaviors.

## 📸 Screenshots

Screenshots from the finished game will appear here. The repository does not yet
contain verified gameplay captures; see [the capture guide](docs/screenshots/README.md)
for the planned shots and how to add them without importing them into Unity.

| Location | Planned capture |
| -------- | --------------- |
| Bedroom | Hospital room and the start of the story |
| Carnival | Carousel and carnival grounds |
| School | Hallway or classroom |
| Asylum | Interior exploration |
| Puzzles | A puzzle in progress |
| Enemy encounters | An encounter during gameplay |

## 🎮 Gameplay

- **Explore connected environments:** Progress through the bedroom, carnival, school, and asylum.
- **Solve environmental puzzles:** Discover hidden numbers, collect items, and interact with objects to unlock new areas.
- **Survive enemy encounters:** Learn how different enemies detect and pursue the player.
- **Use light to investigate:** Interact with torches and use a UV light to uncover clues.
- **Uncover the story:** Read notes and discover details through environmental props and scripted sequences.
- **Experience atmospheric horror:** Fog, lighting, soundtracks, spatial audio, and scene transitions build tension throughout the game.

### Controls

| Action | Input |
| ------ | ----- |
| Move | WASD |
| Look around | Mouse |
| Interact / read notes | E |
| Close note | E or Esc |
| Pause / close menus | Esc |
| Zoom | Hold right mouse button |
| Toggle UV light| F |

Some interactions are available only in specific scenes. Follow the on-screen prompts.

## 🤖 AI Features

FOG includes several enemy behaviors implemented in C#:

- **NavMesh navigation:** Enemies use Unity's NavMesh system to move through the environment and navigate around obstacles.
- **Patrol and pursuit:** Patrolling enemies detect the player through a vision cone and line-of-sight checks, chase them, and investigate their last known position after losing sight.
- **Finite state machines:** Enemy behavior changes between states such as patrol, chase, investigate, roam, search, appear, and vanish.
- **Observation-based movement:** Clown enemies stop while the player is looking at them and move when outside the player's view.
- **Varied approaches:** Clowns use different speeds and approach directions to reduce clustering.
- **Stalker behavior:** A stalker appears periodically, detects the player through sight and movement-based hearing, and searches after losing contact.
- **Sanity-based aggression:** The stalker supports increased movement speed and more frequent appearances as player sanity decreases.
- **Attack feedback:** Enemy encounters use animations, sounds, damage, and death transitions.

## 🛠️ Built With

- **Unity 6000.3.25f1** — Game engine
- **C#** — Gameplay and AI programming
- **Universal Render Pipeline (URP)** — Rendering, lighting, and post-processing
- **Unity NavMesh / AI Navigation** — Enemy navigation and pathfinding
- **Blender** — 3D asset editing and preparation
- **Git / GitHub** — Version control and team collaboration

## 👥 Team

| Member | Role |
| ------ | ---- |
| Daniel Rangosch | Project Manager / Gameplay Developer |
| Aileen Seidl | Monster System Developer |
| Arliette Cordova | Environment and Level Designer |
| Dariana Sanchez Juarez | Game Mechanics Developer |
| Polina Kovalenko | Player Programmer |

## 🚀 How to Run

### Play the Windows Build

**[⬇️ Download FOG for Windows — Google Drive](https://drive.google.com/drive/u/0/folders/1TcN-TFSxj_AWpfuFklQstP5D5JldWdul)**

1. Download and extract the complete Windows build.
2. Keep the executable, its accompanying data folder, and all included files together.
3. Launch the game's `.exe` file.

Unity is not required to play the standalone build.

### Open the Unity Project

#### Requirements

- Unity Hub
- **Unity Editor 6000.3.25f1**
- Git
- Windows Build Support if creating a Windows build

#### Setup

1. Clone the repository:

   ```bash
   git clone https://github.com/rangosch/FOG.git
   ```

2. Open **Unity Hub**.
3. Select **Add → Add project from disk**.
4. Select the **My project** folder inside the cloned repository.
5. Open the project with **Unity 6000.3.25f1**.
6. Allow Unity to import assets and resolve packages.
7. Open **Assets/Scenes/mainMenu.unity**.
8. Press **Play**.

Start from the main menu to experience the intended story progression.

## 📁 Project Structure

Key project locations:

```text
FOG/
├── README.md
├── docs/screenshots/  # Verified gameplay captures, outside Unity Assets
└── My project/
    ├── Assets/
    │   ├── Scenes/       # Main menu and gameplay scenes
    │   ├── scripts/      # Gameplay, audio, UI, and progression
    │   ├── Enemy AIs/    # Enemy behavior scripts and assets
    │   └── Ending/       # Ending and showcase scenes
    ├── Packages/         # Unity package dependencies
    └── ProjectSettings/  # Editor, rendering, and build settings
```

Additional scripts and imported asset packages are stored elsewhere under `Assets/`.

## 📌 Project Status

**Current Status:** Finished. Playable academic project with connected levels, implemented enemy AI, and a complete story progression.

## 🎓 Course

**CAP 4053 – AI for Game Programming**  
**University of Central Florida (UCF)**

## 📄 Credits

The project includes assets from the **BasicHorrorGameAssets** package provided alongside the User1 Productions horror game tutorial.

- **Tutorial:** How To Make A Horror Game In Unity From Start To Finish
- **Creator:** User1 Productions
- **Video:** https://www.youtube.com/watch?v=CG81OmTgv-4

<!-- Add credits for other third-party assets and audio used in the project.
For each item, include its name, creator, source URL, and applicable license or attribution. -->

Additional third-party models, textures, fonts, and audio remain the property of their respective creators and are subject to their original licenses.

---

Developed by **Team 8** for **UCF CAP 4053**.
