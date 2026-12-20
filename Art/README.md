# Ganvest — cursed character art pack

## Approved direction

- **Style:** cursed / deliberately uncanny low-poly caricature.
- **Outfit:** black leather jacket, visible tattoo marks, dyed violet/cyan punk spikes, oversized jewellery.
- **Gameplay silhouette:** very large head and hair silhouette, narrow torso, arms held in an A-pose for easier auto-rigging.
- **Target:** a readable, slightly ridiculous indoor enemy for Lethal Company, not a photorealistic human scan.

## Included model files

| File | Purpose | State |
|---|---|---|
| `Blender/Ganvest_Cursed_Blockout.glb` | Main portable 3D blockout; materials included | Generated; static |
| `Blender/Ganvest_Cursed_Blockout.obj` + `material.mtl` | Compatibility import for Blender/Unity pipelines | Generated; static |
| `Blender/Ganvest_Cursed_Preview.png` | Rendered preview of the mesh | Generated |
| `Blender/build_mesh_blockout.py` | Rebuilds GLB and OBJ using Python + trimesh | Tested in this environment |
| `Blender/create_ganvest_cursed_v13_behavior.py` | Blender-native scene, v12 idle gesture, expressive movement and personality actions, FBX exporter | Python syntax-checked; requires Blender 5.3.1 to run |

The v13 Blender script builds on the accepted v12 rig and preserves the raised-middle-finger idle gesture. It generates `Idle`, `Walk`, `Run`, `Dance`, `Attack`, `Death`, `Observe`, `Summon`, `Talk`, and `Stun`. The resulting rig remains a blockout: inspect shoulders/hips and every new clip in Blender before using it in game. The `.blend` and `.fbx` are not claimed as generated because Blender is not installed in this build environment.

## Rebuild the portable mesh

```bash
python -m pip install trimesh numpy
python build_mesh_blockout.py
```

The script checks that the GLB can be read back and has plausible dimensions. It produces a **non-rigged static mesh**.

## Create Blender scene + FBX

1. Use the project-tested Blender **5.3.1** installation (`C:\Program Files\Blender Foundation\Blender 5.3\blender.exe`).
2. Switch to the Scripting workspace, and run `create_ganvest_cursed_v13_behavior.py`.
3. The script writes `Ganvest_Cursed_Rigged.blend`, `Ganvest_Cursed_Rigged.fbx`, and an optional preview PNG beside itself.
4. Inspect normals, face details, jacket intersections, and scale before using the FBX in a game.

## Rig and animations

The Blender-native script now creates a first-pass humanoid armature using separate anatomical bones and rigid nearest-segment vertex weights. It authors ten procedural actions: `Idle`, `Walk`, `Run`, `Dance`, `Attack`, `Death`, `Observe`, `Summon`, `Talk`, and `Stun`. These are expressive first-pass actions, not motion-capture-quality animation; inspect deformations and transitions before release.

1. Run the Blender script and inspect the armature in Pose Mode. Verify that hair/face stay on `Head`, jacket/torso follow `Spine`/`Chest`, and arms/legs follow their respective bones.
2. Scrub all ten actions. In particular, inspect the raised hand in Idle, shoulder rotations in Summon/Talk, and knee/hip deformation in Walk/Run/Dance/Death. Refine vertex weights where needed.
3. Export `Ganvest_Cursed_Rigged.fbx` from the generated scene. Keep the armature and mesh selected; the script exports all actions as FBX takes.
4. In Unity, set the FBX Rig tab to Humanoid and validate the Avatar. If Unity rejects the non-standard stylized proportions, use Generic and configure the Animator accordingly.
5. The Unity menu `Ganvest Company > Update Animator for 0.3.0` configures Idle/Walk/Run/Dance as loops, configures the remaining actions as one-shots, and wires Observe/Summon/Talk/Stun into the existing controller.

Suggested clip list:

| Clip | Approximate loop | Use |
|---|---:|---|
| Idle / look around | 3–5 s | Neutral patrol |
| Walk | 1–1.5 s | Patrol |
| Run | 0.7–1 s | Hunt |
| Observe | 1 s | Brief eye-contact / stare |
| Summon | 1.25 s | Pepe summoning wind-up |
| Talk | 1 s | Voice phrase gestures |
| Stun | 0.75 s | Short recoil |
| Dance | 2 s | Rare chaotic dance |
| Death | 1.75 s | Collapse / death state |

These are animation targets, not included clips.

## Unity import targets

- Use Unity **2022.3.9f1**, per the current Lethal Company Modding Wiki custom-enemy guide.
- Blender scene scale is intended to be metres; inspect dimensions after FBX import and set Unity Model Importer Scale Factor to `1` unless the final rig export changes scale.
- Apply transforms before export. Export only the character mesh/armature, not the Blender preview camera, lights, or floor.
- Create separate Unity materials for leather, skin, hair, tattoo ink, metal, eyes/teeth. Replace raised placeholder tattoo lines with UV texture/decal artwork during polish.
- The final game prefab must copy the current component hierarchy/references from `LC-ExampleEnemy`; do not assume the static model alone can spawn as a Lethal Company enemy.

## Reference / rights notes

See [`../References/README.md`](../References/README.md). Reference photos are linked, not copied into this project. Do not redistribute third-party photographs, model rips, or original artist audio without permission. The blockout mesh and scripts in this folder were generated for this project and are not a scan or extracted game asset.
