# MenuViews

Mohamed Ahmed

Two workers could read the same value and overwrite one increment. Interlocked.Increment updates the single counter atomically. I would lock a shared gate if several fields had to change together.

## Before

```text
Expected: 400000
Actual:   259639
Expected: 400000
Actual:   146587
Expected: 400000
Actual:   107836
```

## After

```text
Expected: 400000
Actual:   400000
Expected: 400000
Actual:   400000
Expected: 400000
Actual:   400000
```
