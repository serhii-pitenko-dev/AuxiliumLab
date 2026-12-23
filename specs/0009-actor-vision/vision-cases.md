# Vision: cases with their expected cells

Part of spec 0009 (AC-1): 58 maps with the cells that the actor sees, calculated before the implementation. The code follows these pictures, not the other way round; a picture changes only together with the spec.

| Sign | Meaning |
|---|---|
| `A` | the actor |
| `.` `?` | a free cell: visible, not visible |
| `#` `x` | a block: visible, not visible |
| `E` `e` | a target: visible, not visible. Today the exit, later an enemy too. Both are transparent, so the vision treats them alike |

The upper row is the one with the largest Y. Every case also holds turned by 90, 180 and 270 degrees and mirrored: 8 variants, 464 maps in all.

## How the pictures were made
Two programs with different methods gave the same cells for every variant (2026-12-23):
1. symmetric shadowcasting, as in requirement 2 of the spec;
2. **lines of sight**, without any scan. Every block is a diamond that touches the middles of the four sides of its cell. Another cell within the circle is visible when
   - it is free: the straight line between the two centres goes through no diamond, and does not touch diamonds on both of its sides;
   - it is a block: at least one such line reaches the middle line of its cell (the one across the view, without its ends).

The two methods were also compared on all layouts of blocks on 5x3, 3x5, 7x2 and 15x1 grids from every free cell, on a quarter of those on 4x4, and on 30,000 random maps up to 25x25 with radii from 0 to 25: about 1 million maps with their places of the actor, no difference.

## Radius, no blocks

### V-01 radius 0: only the own cell

```text
radius 0
? ? ?
? A ?
? ? ?
```

### V-02 radius 1: no diagonal cells

```text
radius 1
? ? ? ? ?
? ? . ? ?
? . A . ?
? ? . ? ?
? ? ? ? ?
```

### V-03 radius 2

```text
radius 2
? ? ? ? ? ? ?
? ? ? . ? ? ?
? ? . . . ? ?
? . . A . . ?
? ? . . . ? ?
? ? ? . ? ? ?
? ? ? ? ? ? ?
```

### V-04 radius 3

```text
radius 3
? ? ? ? ? ? ? ? ?
? ? ? ? . ? ? ? ?
? ? . . . . . ? ?
? ? . . . . . ? ?
? . . . A . . . ?
? ? . . . . . ? ?
? ? . . . . . ? ?
? ? ? ? . ? ? ? ?
? ? ? ? ? ? ? ? ?
```

### V-05 radius 5: (3,4) and (5,0) are exactly on the circle

```text
radius 5
? ? ? ? ? ? ? ? ? ? ? ? ?
? ? ? ? ? ? . ? ? ? ? ? ?
? ? ? . . . . . . . ? ? ?
? ? . . . . . . . . . ? ?
? ? . . . . . . . . . ? ?
? ? . . . . . . . . . ? ?
? . . . . . A . . . . . ?
? ? . . . . . . . . . ? ?
? ? . . . . . . . . . ? ?
? ? . . . . . . . . . ? ?
? ? ? . . . . . . . ? ? ?
? ? ? ? ? ? . ? ? ? ? ? ?
? ? ? ? ? ? ? ? ? ? ? ? ?
```

### V-06 targets exactly on the circle and just outside of it

```text
radius 5
. ? ? e ? ? ?
. . . E ? ? ?
. . . . . e e
. . . . . ? ?
. . . . . ? ?
A . . . . . ?
```

## Edge of the map

### V-07 in the corner

```text
radius 3
? ? ? ? ?
. ? ? ? ?
. . . ? ?
. . . ? ?
A . . . ?
```

### V-08 at the edge

```text
radius 3
? ? ? ? ? ? ?
? ? ? . ? ? ?
? . . . . . ?
? . . . . . ?
. . . A . . .
```

### V-09 map of one row

```text
radius 3
? . . . A . . . ?
```

### V-10 map of one row, blocks on both sides

```text
radius 5
? ? # . . A . # ?
```

### V-11 map of one column

```text
radius 2
?
.
.
A
.
.
```

### V-12 smallest map

```text
radius 5
A E
```

### V-13 radius larger than the map

```text
radius 100
. . . .
. A . .
. . . .
```

### V-14 block between the actor and the edge

```text
radius 3
. . . ?
A . # ?
. . . ?
```

### V-15 along the edge with a block in the way

```text
radius 4
. . . . ? ?
. . . . ? ?
A . . # ? ?
```

### V-16 enclosed in the corner

```text
radius 5
? ? ? ?
# # ? ?
A # ? ?
```

## One block

### V-17 next to the actor

```text
radius 4
. . . . . ? ?
. . . . . . ?
. . . . . ? ?
. . A # ? ? ?
. . . . . ? ?
. . . . . . ?
. . . . . ? ?
```

### V-18 diagonally next to the actor

```text
radius 4
. ? ? ? ? ?
. . ? ? ? ?
. . ? ? ? ?
. # . . ? ?
A . . . . ?
```

### V-19 two cells away

```text
radius 5
. . . . . ? ?
. . . . . ? ?
A . # ? ? ? ?
. . . . . ? ?
. . . . . ? ?
```

### V-20 a knight's move away

```text
radius 5
. . . . ? ?
. . . ? . ?
. . # . . ?
. . . . . ?
A . . . . .
```

### V-21 far diagonal

```text
radius 5
. ? ? ? ? ?
. . . . ? ?
. . . ? . ?
. . # . . ?
. . . . . ?
A . . . . .
```

### V-22 exactly on the circle

```text
radius 3
. . . ? ?
. . . ? ?
A . . # ?
. . . ? ?
. . . ? ?
```

### V-23 just outside of the circle

```text
radius 3
. . . ? ?
. . . x ?
A . . . ?
```

## Two and more blocks

### V-24 one behind the other

```text
radius 5
. . . . . ? ?
A . # x ? ? ?
. . . . . ? ?
```

### V-25 one behind the other with a gap: the farther one is hidden

```text
radius 5
. . . . . ? ?
A . # ? x ? ?
. . . . . ? ?
```

### V-26 touching only by their corners, next to the actor

```text
radius 5
? ? . . ? ?
? ? . . . ?
? . . . . ?
# . . ? ? ?
A # ? ? ? ?
```

### V-27 touching only by their corners, across the view

```text
radius 5
. . ? . ? ?
. ? ? . . ?
. # . ? ? ?
. . # ? . ?
A . . . . .
```

### V-28 touching only by their corners, along the view

```text
radius 5
. . . ? ? ?
. . ? ? ? ?
. . x ? . ?
. # . . . ?
A . . . . .
```

### V-29 diagonal chain across the view

```text
radius 5
? . ? . ? ?
# ? ? . . ?
. # . ? ? ?
. . # ? . ?
A . . # ? ?
```

### V-30 a gap of one cell straight ahead

```text
radius 5
. . # ? ? ?
. . # ? . ?
A . . . . .
. . # ? . ?
. . # ? ? ?
```

### V-31 a gap of one cell seen at an angle

```text
radius 5
. . . # ? ?
. . . . ? ?
. . . # ? ?
. . . # ? ?
A . . # ? ?
```

### V-32 the line touches two blocks from opposite sides: closed

```text
radius 5
. . ? ? ? ?
. . ? ? e ?
. # . # ? ?
A . . . . .
```

### V-33 the line touches one block only: open

```text
radius 5
. . ? ? E ?
. # . . . ?
A . . . . .
```

### V-34 letter L, from its open side

```text
radius 5
. . . ? ? x
. . # ? ? x
. . # # # x
. . . . . ?
A . . . . .
```

### V-35 letter from the chat

```text
radius 5
. . . ? ? ? ?
. . ? ? ? ? ?
. . # x ? . ?
. . # . . . ?
. A . . . . .
```

## Walls and rooms

### V-36 closed wall

```text
radius 5
? ? ? ? ? ? ?
? ? ? ? ? ? ?
# # # # # # #
. . . . . . .
. . . A . . .
```

### V-37 wall with a door straight ahead

```text
radius 5
? ? . . . ? ?
? ? ? . ? ? ?
# # # . # # #
. . . . . . .
. . . A . . .
```

### V-38 wall with a door at the side

```text
radius 5
? ? ? ? ? ? .
? ? ? ? ? ? .
# # # # # . #
. . . . . . .
. . . A . . .
```

### V-39 corridor

```text
radius 5
# # # # # x x
A . . . . . ?
# # # # # x x
```

### V-40 corridor with a corner

```text
radius 6
# # # # # ? x
A . . . . . #
# # # # # # x
```

### V-41 eight blocks around

```text
radius 5
? ? ? ? ?
? # # # ?
? # A # ?
? # # # ?
? ? ? ? ?
```

### V-42 four straight blocks around: it sees through the corners

```text
radius 5
. . . ? . . .
? . . # . . ?
? ? # A # ? ?
? . . # . . ?
. . . ? . . .
```

### V-43 four diagonal blocks around

```text
radius 4
? ? . . . ? ?
? ? . . . ? ?
. . # . # . .
. . . A . . .
. . # . # . .
? ? . . . ? ?
? ? . . . ? ?
```

## A target and a block

### V-44 before the block

```text
radius 5
. . . . . ? ?
A . E # ? ? ?
. . . . . ? ?
```

### V-45 behind the block

```text
radius 5
. . . . . ? ?
A . # e ? ? ?
. . . . . ? ?
```

### V-46 behind the block with a gap

```text
radius 5
. . . . . ? ?
A . # ? e ? ?
. . . . . ? ?
```

### V-47 beside the block

```text
radius 5
. . E . . ? ?
A . # ? ? ? ?
. . . . . ? ?
```

### V-48 diagonally behind the block

```text
radius 5
. . . E . ? ?
A . # ? ? ? ?
. . . . . ? ?
```

### V-49 diagonally behind a diagonal block

```text
radius 5
. . ? ? ? ?
. . e ? . ?
. # . . . ?
A . . . . .
```

### V-50 in the corner of two blocks, on their near side

```text
radius 5
. . . ? ? ?
. . # # . ?
. . . E # ?
. . . . . ?
A . . . . .
```

### V-51 in the corner of two blocks, on their far side

```text
radius 5
. . . . ? ?
. . . . e ?
. . . # # ?
. . . . . ?
A . . . . .
```

### V-52 behind two blocks that touch by their corners

```text
radius 5
? ? . . . ?
? . . . . ?
# E . ? ? ?
A # ? ? ? ?
```

### V-53 two targets in a row do not hide each other

```text
radius 5
. . . . . ? ?
A . E E . # e
. . . . . ? ?
```

### V-54 in the door

```text
radius 5
? ? ? . ? ? ?
# # # E # # #
. . . . . . .
. . . A . . .
```

### V-55 beside the door, behind the wall

```text
radius 5
? ? e . ? ? ?
# # # . # # #
. . . . . . .
. . . A . . .
```

### V-56 on the edge of the shadow: visible, one cell farther: hidden

```text
radius 6
. . . . . . ? ?
. . . . E e ? ?
A . # ? ? ? ? ?
. . . . . ? ? ?
```

### V-57 next to the actor on all sides

```text
radius 1
e E e
E A E
e E e
```

### V-58 in the corner of the map behind a block

```text
radius 5
# E
A #
```
