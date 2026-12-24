# Fret art tools

Only needed to change the fret artwork. `fret.c` is a small path tracer for an original fret model, seen from the game's camera angle. The Python scripts need `numpy`, `opencv-python` and `oidn`.

On Linux, from this folder:

```
gcc -O3 -march=native -ffast-math fret.c -o fret -lm -lpthread
# width, height, samples per pixel, slot, height raised, output (more samples = less noise)
for s in -2 -1 0 1 2; do ./fret 1024 512 100 $s 0 R$s.f32; ./fret 1024 512 100 $s .13 U$s.f32; done
python bake_rim.py
python bake_arcade.py
```

`style.py` holds the look of both styles. The bake scripts write `src/frets_*.bin`; rebuild the mod afterwards.
