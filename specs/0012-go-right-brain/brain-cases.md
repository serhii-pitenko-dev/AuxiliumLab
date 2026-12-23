# Go-right brain: cases with their expected steps

Part of spec 0012 (AC-1): 26 maps with the steps of the actor, calculated before the implementation. The code follows these lists, not the other way round; a list changes only together with the spec.

`A` the actor, `E` the exit, `#` a block, `.` a free cell. The upper row is the one with the largest Y. *up* and *down* are the side that was drawn at the start of the episode (requirement 5): episode seed 2 gives *up*, seed 1 *down* for actor id 1. A blocked step is in the list like any other.

## How the lists were made
Two programs, the second written separately from the text of the requirements (other data structures, and lines of sight instead of shadowcasting for the vision), gave the same steps for every case, and also on 22,080 runs on random maps from 2x1 to 14x13 with 0 to 50% blocks, the radii -1, 0, 1, 2, 5 and both sides (2026-12-23).

## Cases

### B-01 the exit is visible at once

```text
radius 5, shortest path 3
A . . E
```

- up and down: 3 steps: right x3

### B-02 the smallest map

```text
radius 5, shortest path 1
A E
```

- up and down: 1 step: right

### B-03 a corridor longer than the radius

```text
radius 2, shortest path 10
A . . . . . . . . . E
```

- up and down: 10 steps: right x10

### B-04 nothing in the way, the exit is not visible at the start

```text
radius 3, shortest path 8
. . . . . . . . E
. . . . . . . . .
. . . . . . . . .
A . . . . . . . .
```

- up and down: 9 steps: right x6, up-right, up, up-right

### B-05 a block in front, both ways around are equal: the side decides

```text
radius 5, shortest path 6
. . . . . . .
. . . . . . .
A . # . . . .
. . . . . . .
. . . . . . E
```

- up: 6 steps: right, up-right, right, down-right x3
- down: 6 steps: right, down-right, right x3, down-right

### B-06 a dead end in front of the actor

```text
radius 5, shortest path 10
. . . . . . . . . .
. . # # # # . . . .
. . . . . # . . . .
A . . . . # . . . .
. . . . . # . . . .
. . # # # # . . . .
. . . . . . . . . E
```

- up: 14 steps: right, up x2, up-right, right x4, down x3, down-right x3
- down: 11 steps: right, down x2, down-right, right x7

### B-07 a dead end deeper than the radius: the way back is known only from memory

```text
radius 3, shortest path 13
. . . . . . . . . . . .
. # # # # # # # # # # .
. . . . . . . . . . # .
A . . . . . . . . . # .
. . . . . . . . . . # .
. # # # # # # # # # # .
. . . . . . . . . . . E
```

- up: 32 steps: right x8, left x6, up-left x2, up-right, right x9, down-right, down x5
- down: 27 steps: right x8, left x6, down-left x2, down-right, right x10

### B-08 a block hides the exit, which comes into sight after a detour

```text
radius 5, shortest path 5
. . . . .
. # # . .
A . # . E
. # # . .
. . . . .
```

- up: 5 steps: up, up-right, right, down-right x2
- down: 5 steps: down, down-right, right, up-right x2

### B-09 the last column without the exit in sight: the side decides, exit at the top

```text
radius 2, shortest path 5
. . . E
. . . .
. . . .
. . . .
. . . .
A . . .
. . . .
. . . .
. . . .
. . . .
```

- up: 7 steps: right x2, up-right, up x4
- down: 13 steps: right x2, down-right, down x2, up x8

### B-10 the last column without the exit in sight, exit at the bottom

```text
radius 2, shortest path 5
. . . .
. . . .
. . . .
. . . .
A . . .
. . . .
. . . .
. . . .
. . . .
. . . E
```

- up: 13 steps: right x2, up-right, up x2, down x8
- down: 7 steps: right x2, down-right, down x4

### B-11 the last column is closed above and below by a block: the way goes back to the left

```text
radius 2, shortest path 4
. . . E
. . . .
. . . #
. . . .
A . . .
. . . .
. . . #
. . . .
. . . .
```

- up: 16 steps: right x2, up-right, down x2, down-left, down-right, down-left, up x6, up-right, up
- down: 8 steps: right x2, down-right, up x2, up-left, up-right, up

### B-12 the actor starts in the corner: down is not possible

```text
radius 2, shortest path 6
. . E
. . .
. . .
. . .
. . .
. . .
A . .
```

- up and down: 7 steps: right, up-right, up x5

### B-13 a wall with one door at the far end

```text
radius 3, shortest path 8
. . . . # . . . .
. . . . # . . . .
. . . . # . . . E
A . . . # . . . .
. . . . # . . . .
. . . . # . . . .
. . . . . . . . .
```

- up: 13 steps: right x2, up, down x2, down-right x2, right x2, up-right, up x2, up-right
- down: 11 steps: right x2, down, down-right x2, right x2, up-right, up x2, up-right

### B-14 the exit is in a pocket that opens to the left

```text
radius 3, shortest path 5
. . . . . .
. . . . . #
. . . # # E
A . . # . .
. . . # . #
. . . . . .
```

- up: 5 steps: up-right x2, right x2, down-right
- down: 6 steps: down-right, right, down-right, up-right, up, up-right

### B-15 only a diagonal way

```text
radius 5, shortest path 2
. # .
A # E
# . #
```

- up and down: 2 steps: down-right, up-right

### B-16 radius 0: blocks are found by walking into them

```text
radius 0, shortest path 3
. . . .
. # # .
A # . E
. . . .
```

- up: 8 steps, 2 blocked: up-right, right, down-right, up-right x2, up, down x2
- down: 4 steps: down-right, right x2, up

### B-17 radius 0: an open corridor

```text
radius 0, shortest path 4
A . . . E
```

- up and down: 4 steps: right x4

### B-18 radius 1: a free diagonal cell is not visible, the actor tries it

```text
radius 1, shortest path 3
# # . E
A # . #
# . # #
```

- up: 4 steps, 1 blocked: up-right, down-right, up-right x2
- down: 4 steps, 1 blocked: down-right, up-right, down-right, up-right

### B-19 radius 1: the diagonal cell that is tried is a block

```text
radius 1, shortest path 5
. . . . . .
A . . # . .
. . . # . E
. . . # . .
. . . . . .
```

- up: 7 steps: right x2, up-right, right x2, down x2
- down: 8 steps, 1 blocked: right x2, down-right, up-right, right x2, down x2

### B-20 radius -1: the whole map is known, the shortest path at once

```text
radius -1, shortest path 10
. . . . . . . . . .
. . # # # # . . . .
. . . . . # . . . .
A . . . . # . . . .
. . . . . # . . . .
. . # # # # . . . .
. . . . . . . . . E
```

- up and down: 10 steps: down, down-right x2, right x7

### B-21 radius 1: a winding corridor with walls that stand at the edge

```text
radius 1, shortest path 7
. # . . .
. # . # .
. # . # .
A . . # E
```

- up and down: 12 steps, 3 blocked: right x2, up-right, up, up-right, up-left, up, up-right, right, down x3

### B-22 the exit is visible, but no way to it is known yet

```text
radius 5, shortest path 4
. . . . # #
. # # . E .
A . . # . .
```

- up and down: 4 steps: right x2, up-right, right

### B-23 the exit is behind the actor, not in the last column

```text
radius 2, shortest path 4
. . . . . .
. # . . . .
E # . A . .
. # . . . .
. . . . . .
```

- up: 16 steps: right, up-right, down, down-left x2, up x3, left, up-left, down-right, down x2, down-left, up-left, up
- down: 16 steps: right, down-right, up, up-left x2, down x3, left, down-left, up-right, up x2, up-left, down-left, down

### B-24 the actor starts in the last column, the exit is inside the map

```text
radius 2, shortest path 4
. . . . . .
. . . . . .
. E . . . .
. . . . . .
. . . . . A
. . . . . .
```

- up and down: 11 steps: up x3, up-left, down x4, left, up-left x2

### B-25 the target stays although an equally good one is nearer now

```text
radius 2, shortest path 3
. . . E
A . . #
. . . .
```

- up and down: 3 steps: right x2, up-right

### B-26 the last column: the side stays the same when a detour is needed

```text
radius 6, shortest path 6
. . . . . E
. . . . # .
. . . . . #
# # . . # #
A . . . # .
. . . . # .
. . . . . .
. . # . # .
. # . # . .
. . # . . .
. . # # . .
# . . . . .
```

- up: 12 steps: right x2, down-right x2, up-right, down-left, up-left, up x2, up-right x2, up
- down: 12 steps: right x2, down-right x3, up-left x2, up x2, up-right x2, up
