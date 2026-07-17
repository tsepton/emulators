# CHIP-8 Interpreter — Learning Exercise

A conceptual spec + milestone plan. No code here — this is yours to design and write in C#/.NET.

---

## 0. Notation Primer

A few pieces of vocabulary and notation get used constantly throughout this spec. Worth having these solid before reading further.

### Hexadecimal addresses (`0x200`, etc.)
The `0x` prefix means "the following digits are in hexadecimal (base 16)," as opposed to decimal (base 10). It's a C-family convention (C, C++, C#, Java, JS all use it) so readers and compilers don't mistake a hex literal for a decimal one.

Hex is used throughout low-level programming because it's a clean shorthand for binary: each hex digit maps to exactly **4 bits (a nibble)**, no remainder.

| Hex | Binary | Hex | Binary |
|---|---|---|---|
| 0 | 0000 | 8 | 1000 |
| 1 | 0001 | 9 | 1001 |
| 2 | 0010 | A | 1010 |
| 3 | 0011 | B | 1011 |
| 4 | 0100 | C | 1100 |
| 5 | 0101 | D | 1101 |
| 6 | 0110 | E | 1110 |
| 7 | 0111 | F | 1111 |

(Hex only has 16 symbols — `0`–`9`, then `A`–`F` standing in for 10–15 — since it's base 16.)

To convert to decimal, each hex digit is a power of 16, read right to left, the same way decimal digits are powers of 10:

`0x200` = `2×16² + 0×16¹ + 0×16⁰` = `2×256` = **512**

For this project, an "address" like `0x200` is nothing more than an index into a flat byte array — `memory[0x200]` is exactly the same as `memory[512]`. The hex is purely a human-readability convention, and it lines up cleanly with byte/instruction widths: a **nibble** = 4 bits = 1 hex digit, a **byte** = 8 bits = 2 hex digits, and a CHIP-8 instruction (2 bytes) = 4 hex digits (e.g. `0x00E0`, `0xA22A`).

### Registers
A **register** is a tiny, extremely fast storage slot that lives directly on the CPU, as opposed to memory (RAM), which is much larger but comparatively slower to access. A CPU's instructions mostly operate on registers rather than reaching into arbitrary memory addresses, because that's simpler and faster in hardware. A register holds one single value at a time.

CHIP-8 has **16 general-purpose registers, named `V0` through `VF`**:
- The `V` is just the fixed label for "this is one of the 16 general-purpose registers" — short for "variable," since games use them to hold whatever data they need (scores, coordinates, loop counters, etc.), much like a variable in code.
- The digit after `V` (`0`–`F`, hex again) says *which* of the 16 registers — `VF` is register #15, the 16th one, since counting starts at `V0`.
- Each register is **8-bit**, holding a value `0`–`255` (one byte). In C# terms, a register is nothing more than a single `byte`, and the whole register file is naturally a `byte[16]`.
- `VF` is architecturally special: several instructions use it as a **flag register** — set to 1/0 as a side effect to indicate a carry, a borrow, or a sprite-draw collision. This is a resource-saving convention from the original hardware design (avoiding a dedicated 17th "flags" register), not something you'd derive on your own — it's simply part of the spec.

Other CPU-side values you'll meet later — the 16-bit index register `I`, the program counter (PC), and the timers — are more of the same underlying idea (small, fast, CPU-local values), just serving different jobs than the general-purpose `V` registers, and each typically only needs one instance rather than 16.

### Opcode placeholder notation (`8XY4`, `NNN`, etc.)
An **opcode** is short for "operation code" — just the term for a single machine instruction, encoded as raw bits rather than human-readable text. CHIP-8 opcodes are always 2 bytes (4 hex digits).

Patterns like `8XY4` in the opcode table are **not literal values** — they're templates describing a whole family of instructions, where certain letters are placeholders filled in by whatever's actually in the fetched instruction's nibbles:

- **`X`, `Y`** — register-selector placeholders. Each is a nibble telling you *which* of the 16 `V` registers to use (a value 0–15, used as an index into your register array). `VX` means "the register selected by the X nibble," `VY` likewise for Y — not a fixed register, it depends on the real instruction.
- **`N`** — a single nibble used as a raw numeric value (not a register selector).
- **`NN`** — a byte (8-bit immediate value).
- **`NNN`** — a 12-bit memory address.
- Digits that appear literally in the pattern (like the leading `8` and trailing `4` in `8XY4`) are fixed — they identify which specific instruction/family this is, and stay the same across every instance of that instruction.

Worked example: the pattern `8XY4` means "add `VY` into `VX`, set `VF` on overflow." If you fetch a real opcode `0x8344` from a ROM: the leading `8` says "arithmetic/logic family," the `3` fills in `X` (so `V3`), the `4` fills in `Y` (so `V4`), and the trailing `4` says "this is specifically the add operation." So `0x8340` decodes to: **add the value in `V4` into `V3`, set `VF` to 1 if that overflowed past 255, else 0.** A different opcode like `0x8AB4` is the same operation (add), just acting on `VA` and `VB` instead.

Practically, your decode step extracts `X` and `Y` (and/or `N`/`NN`/`NNN`) as integers from the fetched opcode via bit-shifting/masking, then uses `X`/`Y` as indices into your register array to get the actual values the instruction operates on.

### Bitwise operations (AND / OR / XOR / shift / mask)
These show up constantly, both in decoding opcodes and in several instructions themselves — worth having crisp definitions rather than a vague memory of them.

- **AND (`&`)**: compares two values bit by bit; each result bit is 1 only if *both* input bits are 1. Commonly used to "mask" — i.e. zero out — bits you don't care about. E.g. to pull just the low nibble out of a byte, you `AND` with `0x0F` (binary `0000 1111`), which forces the high nibble to 0 and leaves the low nibble untouched.
- **OR (`|`)**: each result bit is 1 if *either* input bit is 1. Used to combine/set bits.
- **XOR (`^`)**: each result bit is 1 if the two input bits *differ*. This is the operation behind CHIP-8's sprite drawing (§1.6) — XOR-ing a pixel with `1` flips it, XOR-ing with `0` leaves it unchanged, which is exactly why drawing the same sprite twice at the same spot erases it.
- **Shift (`<<`, `>>`)**: slides all the bits in a value left or right by some number of positions, discarding bits that fall off the end. Shifting is how you isolate a nibble that isn't already at the low end of a value — e.g. the first nibble of a 2-byte opcode is found by shifting right 12 bits (or masking with `0xF000` and then shifting).
- **Nibble extraction in general**: since a hex digit *is* a nibble, extracting "the second hex digit of this opcode" is just a mask-and-shift operation. This is the actual mechanical work behind decoding a pattern like `8XY4` into real `X`/`Y` integers.

### Endianness ("big-endian")
When a value is bigger than one byte (like a 2-byte CHIP-8 instruction), it has to be stored as multiple bytes in memory, in some order. **Big-endian** means the most-significant byte (the "biggest" part of the value) is stored first, at the lower address — the natural, left-to-right reading order humans use for numbers. CHIP-8 instructions are big-endian, so if you fetch the two bytes at `[PC]` and `[PC+1]`, the byte at `[PC]` is the *high* byte and `[PC+1]` is the *low* byte; combining them into one 16-bit opcode means `(highByte << 8) | lowByte`, not the other way around.

### Carry, borrow, and overflow
An 8-bit register can only hold `0`–`255`. **Overflow** is what happens when an operation's true mathematical result exceeds what fits (e.g. `200 + 100 = 300`, which doesn't fit in a byte) — the value wraps around, and hardware traditionally flags this via a **carry** bit (carry = 1 means "the result overflowed and wrapped"). **Borrow** is the equivalent concept for subtraction — it's set when the result would go negative and has to "borrow" from a higher place value (e.g. `5 - 10` can't be represented in an unsigned byte, so a borrow flag records that it happened). This is exactly what `VF` is used to record after `8XY4`/`8XY5`/`8XY7` in the opcode table — the flag is the machine's way of telling a program "that arithmetic didn't fit cleanly, here's what to do about it," since CHIP-8 has no wider datatype to hold the "correct" oversized result.

### BCD (binary-coded decimal)
A way of representing a decimal number by storing **each individual decimal digit separately**, rather than as one pure binary value. E.g. the number 156 in BCD isn't just the byte `156` — it's split into its hundreds digit (1), tens digit (5), and ones digit (6), each stored on its own. `FX33` in the opcode table asks you to take a register's value and produce exactly this 3-digit breakdown, because CHIP-8 games use it to display scores digit-by-digit as individual on-screen sprites (via the font set from §1.5), and a screen can't "draw" a raw binary number — it can only draw individual digit characters.

### Hz (Hertz / frequency)
**Hertz** is a unit meaning "times per second." So "60 Hz" (used for the timers in §1.4) means "60 times per second," and a CPU cycle rate of, say, "700 Hz" means roughly 700 instructions executed per second. This is the unit you'll be reasoning in when you design how often your timer-decrement logic runs versus how often your instruction-execution loop runs — two independent per-second rates.

---

## 1. The Machine, Conceptually

Think of CHIP-8 as a tiny fantasy console. Your job is to model each of these pieces as state, and write a loop that mutates that state one instruction at a time.

### 1.1 Memory
- **4,096 bytes (4 KB)** of addressable memory, addresses `0x000`–`0xFFF`.
- `0x000`–`0x1FF` (the first 512 bytes) were historically reserved for the interpreter itself on real hardware. Modern emulators use this space to store the **built-in font set** (see 1.5).
- Most programs (ROMs) are loaded starting at address **`0x200`**. (A rarer variant, ETI 660 programs, loaded at `0x600` — you can ignore this.)
- Memory is a flat byte array — there's no separation between "code" and "data"; instructions and sprite data live in the same address space.

### 1.2 Registers
- **16 general-purpose 8-bit registers**, named `V0` through `VF`.
- `VF` is special: many instructions use it as a **flag register** — e.g. it's set to 1/0 to indicate a carry, a borrow, or a collision, as a side effect of arithmetic or drawing operations. Your code needs to *not* let the "normal" result of an instruction overwrite this flag before the flag itself is written, and vice versa — a classic ordering bug.
- One 16-bit **index register `I`**, mostly used to hold memory addresses (e.g. "where is the sprite I'm about to draw").
- One 16-bit **program counter (PC)**, pointing at the next instruction to execute. It's *not* one of the V registers.

### 1.3 The Stack
- Used only for **subroutine calls** (`CALL`/`RETURN`), nothing else — CHIP-8 has no general-purpose push/pop.
- Traditionally **16 levels deep**. Each entry stores a return address (the PC value to resume at).
- There's no explicit stack pointer register you need to expose — just track it internally however you like (array + index, `Stack<ushort>`, etc. — your call).

### 1.4 Timers
- **Delay timer**: an 8-bit value that, whenever it's non-zero, **decrements at 60 Hz**, completely independent of how fast you're executing instructions. Games poll it to time things (e.g. "wait half a second").
- **Sound timer**: same decrement behavior, but the system should emit a beep for as long as this value is non-zero.
- This is one of the trickiest parts conceptually: **your CPU instruction execution rate and your 60 Hz timer rate are two different clocks.** If you tie timer decrement to "once per instruction," your game timing will be wrong. You need two independent cadences.

### 1.5 The Font Set
- CHIP-8 has a **built-in hexadecimal font**, characters `0`–`9` and `A`–`F`, because games display things like scores using them via a dedicated instruction (see opcode `FX29`).
- Each character is a sprite **4 pixels wide × 5 pixels tall**, so each character is represented by **5 bytes** (each byte = one row, only the top 4 bits of each byte are meaningful).
- By convention, this font data is placed somewhere in the reserved low memory (`0x000`–`0x1FF`) — a common convention is starting at `0x050`, but the exact address is your choice, as long as you're consistent and the `FX29` opcode calculates addresses relative to wherever you put it.
- You'll need to source or hand-derive the actual 16×5 = 80 bytes of font sprite data — this is publicly documented as part of the CHIP-8 spec (search "chip8 font set hex values"); I'm leaving that lookup to you as it's a completely mechanical, non-conceptual step.

### 1.6 Display
- **64 pixels wide × 32 pixels tall**, monochrome (each pixel is on or off — no color, no greyscale).
- Sprites are drawn via **XOR compositing**: drawing a sprite toggles pixels rather than overwriting them. If drawing causes any pixel to flip from *on* to *off*, that's a **collision**, and `VF` must be set to 1 (0 otherwise). This XOR+collision behavior is exactly how simple animation and hit-detection worked in these early games — moving a sprite is done by drawing it, then drawing it again at the old position to erase it.
- Sprites are always **8 pixels wide**, and between **1 and 15 pixels tall** — the height is encoded directly in the draw instruction.
- Coordinates wrap: a sprite drawn partially off the right/bottom edge should wrap around to the other side conceptually consistent with how the original interpreter behaved (this becomes relevant once you hit test ROMs that check it).

### 1.7 Input
- A **16-key hexadecimal keypad**, keys `0`–`F`.
- On real hardware this was arranged as a 4×4 grid; most modern emulators remap it onto the left side of a QWERTY keyboard, commonly:

  ```
  Original      Typical PC mapping
  1 2 3 C       1 2 3 4
  4 5 6 D  -->  Q W E R
  7 8 9 E       A S D F
  A 0 B F       Z X C V
  ```
- Three opcodes interact with input: "skip if key X is pressed," "skip if key X is *not* pressed," and "block execution until any key is pressed, then store it in register X." That last one is a genuine **blocking/waiting** instruction — worth thinking about how you want to model that in your execution loop without freezing your whole application.

### 1.8 The Fetch-Decode-Execute Cycle
Every instruction is exactly **2 bytes (16 bits)**, stored big-endian. Each cycle:
1. **Fetch** the 2 bytes at `[PC]` and `[PC+1]`.
2. **Advance PC by 2** (before or conceptually "as part of" execution — but note some instructions, like jumps and calls, will overwrite PC again afterward, so ordering matters).
3. **Decode**: CHIP-8 opcodes are conventionally described nibble-by-nibble (a nibble = 4 bits = one hex digit). You'll see the spec written using placeholders like:
   - `N` — a single nibble (4-bit value)
   - `NN` — a byte (8-bit immediate value)
   - `NNN` — a 12-bit memory address
   - `X`, `Y` — a nibble used to select one of the 16 V registers
   The first nibble of the instruction almost always tells you the *instruction family*; the rest tell you the operands.
4. **Execute** the corresponding operation against your machine state.

### 1.9 Instruction Set (conceptual — what each opcode *does*, not how to code it)

I'm describing behavior in prose/pattern form. Translating "the pattern `8XY4` means add VY into VX, and set VF on overflow" into working C# is the exercise.

| Pattern | Category | What it does |
|---|---|---|
| `00E0` | Display | Clear the entire screen (all pixels off). |
| `00EE` | Flow | Return from a subroutine: pop an address off the stack into PC. |
| `1NNN` | Flow | Jump to address `NNN` (set PC = NNN). |
| `2NNN` | Flow | Call subroutine at `NNN`: push current PC onto the stack, then jump. |
| `3XNN` | Cond | Skip the next instruction if `VX == NN`. |
| `4XNN` | Cond | Skip the next instruction if `VX != NN`. |
| `5XY0` | Cond | Skip the next instruction if `VX == VY`. |
| `6XNN` | Const | Set `VX = NN`. |
| `7XNN` | Const | Set `VX = VX + NN` (this add does **not** affect VF — a common source of confusion vs. `8XY4`). |
| `8XY0` | Assign | `VX = VY`. |
| `8XY1` | BitOp | `VX = VX OR VY`. |
| `8XY2` | BitOp | `VX = VX AND VY`. |
| `8XY3` | BitOp | `VX = VX XOR VY`. |
| `8XY4` | Math | `VX = VX + VY`; set `VF = 1` if there's a carry (result > 255), else `0`. |
| `8XY5` | Math | `VX = VX - VY`; set `VF = 1` if **no** borrow occurred (VX >= VY before subtracting), else `0`. (Yes, the flag polarity is the "wrong way round" from what most people expect — verify this carefully against a reference once you implement it.) |
| `8XY6` | BitOp | Shift `VX` right by 1; `VF` is set to the bit that was shifted out. *(Note: there is a well-known "quirk" here across different original implementations regarding whether this reads from VY or VX — flagged for you now so you know to watch for it later — see §3.) |
| `8XY7` | Math | `VX = VY - VX`; VF set the same "no borrow" way as `8XY5`, operands reversed. |
| `8XYE` | BitOp | Shift `VX` left by 1; `VF` set to the bit shifted out. Same quirk caveat as `8XY6`. |
| `9XY0` | Cond | Skip next instruction if `VX != VY`. |
| `ANNN` | MEM | Set `I = NNN`. |
| `BNNN` | Flow | Jump to address `NNN + V0`. |
| `CXNN` | Rand | `VX = (random byte) AND NN`. |
| `DXYN` | Display | Draw an 8×N sprite located at memory address `I`, at screen position `(VX, VY)`, using XOR compositing as described in §1.6. Set VF per collision rule. |
| `EX9E` | KeyOp | Skip next instruction if the key with the value in `VX` is currently pressed. |
| `EXA1` | KeyOp | Skip next instruction if the key with the value in `VX` is **not** pressed. |
| `FX07` | Timer | `VX = ` current value of the delay timer. |
| `FX0A` | KeyOp | Block execution until a key is pressed, then store that key's value in `VX`. |
| `FX15` | Timer | Set the delay timer = `VX`. |
| `FX18` | Sound | Set the sound timer = `VX`. |
| `FX1E` | MEM | `I = I + VX`. (On some original hardware this could also set VF on overflow past `0xFFF` — an undocumented behavior some games rely on; you can add it later if a test ROM asks for it.) |
| `FX29` | MEM | Set `I` = the memory address of the built-in font sprite for the hex digit in `VX`. |
| `FX33` | BCD | Take the value in `VX`, compute its **binary-coded decimal** representation (hundreds, tens, ones digits), and store those 3 digits at addresses `I`, `I+1`, `I+2` respectively. |
| `FX55` | MEM | Store registers `V0` through `VX` into memory starting at address `I`. |
| `FX65` | MEM | Load registers `V0` through `VX` from memory starting at address `I`. |

That's the whole instruction set — 34 distinct behaviors. Compare that to a real CPU's few hundred, and you'll see why this is a good starting project.

---

## 2. Your Assignment

Build a .NET solution that can load a CHIP-8 ROM file (raw binary) into memory at `0x200`, run the fetch-decode-execute loop against it, and render the 64×32 display — however you like (console, WinForms, WPF, a tiny web front-end, whatever gets you moving fastest; I'd personally suggest starting with something dead simple like drawing to a console grid of characters before investing in a graphical front end).

I'm **not** telling you:
- How to structure your opcode dispatch (giant switch? dictionary of delegates? pattern matching on a struct? — pick whatever you find cleanest)
- What your core `Cpu`/`Chip8`/`Machine` type should look like
- How to decouple timing (CPU cycle rate vs. 60 Hz timer rate) — that's a genuinely interesting design problem, think about it
- How to wire up the display/input — that's presentation-layer, your choice

### Milestone 0 — Skeleton
Set up your solution, get a ROM's raw bytes loaded into a 4KB memory buffer at the right offset, and get your fetch loop reading 2-byte instructions and advancing the PC, even before you implement any opcodes. Log each fetched opcode's raw hex to the console — you should see a stream of hex pairs as your program "executes" a ROM without doing anything with them yet.

### Milestone 1 — CHIP-8 splash screen (first real test)
Download the test ROMs here: **https://github.com/Timendus/chip8-test-suite** (grab `1-chip8-logo.ch8` — under the built binaries/releases, or build the suite yourself per the repo's instructions).

This specific ROM was deliberately designed to need the smallest possible subset of opcodes: it doesn't use `7XNN` (add-to-register) at all, and it only ever draws sprites at X-coordinates that are multiples of 8, so you don't even need to handle sub-byte pixel shifting in your draw routine yet.

**Opcodes required:** `00E0`, `6XNN`, `ANNN`, `DXYN`, `1NNN` (jump), plus whatever minimal control flow the ROM uses to loop.

**Expected output:** after running for a defined number of cycles, a simple splash screen/logo pattern should appear on your 64×32 display and then the ROM loops in place (it's *supposed* to hang afterward — that's success, not a bug).

### Milestone 2 — The IBM logo (the classic rite of passage)
Same repository, `2-ibm-logo.ch8`.

**Opcodes required:** everything from Milestone 1, plus real, unaligned sprite drawing (X coordinates that aren't multiples of 8), so your `DXYN` implementation needs to correctly shift sprite bytes into place against your screen buffer.

**Expected output:** run it for roughly 20 cycles — you should see the unmistakable blocky "IBM" logo rendered on screen. If you keep running it past that point, the ROM will deliberately jump into an infinite loop — that's the expected, correct behavior, not a hang bug. This ROM has been used to sanity-check CHIP-8 interpreters for decades; getting this right is a real milestone, not a toy checkbox.

### Milestone 3 — Corax+ opcode test & Flags test
Same repository — these are more exhaustive tests that print PASS/FAIL-style output directly onto the CHIP-8 display for each opcode category (arithmetic, logic, flags, etc.).

**Expected output:** literal readable text on the emulated screen telling you which opcodes pass or fail — this is your first "self-grading" milestone. Anything that shows as failing tells you exactly which instruction to go debug.

### Milestone 4 — Quirks test
Also in the same repo. This is where you'll discover that "the CHIP-8 spec" isn't perfectly singular — several real-world interpreters (COSMAC VIP vs. later SUPER-CHIP implementations) disagreed on subtle behaviors:
- Whether `8XY6`/`8XYE` (shift) read from VY or operate purely on VX in place
- Whether `FX55`/`FX65` (register load/store) modify `I` itself as a side effect or leave it unchanged
- Whether `BNNN` uses `V0` or `VX` as the offset register
- Display wait/vblank timing behavior around drawing

You don't need to support every quirk mode — just be aware these exist so you're not confused when a real-world game ROM behaves "wrong" against your implementation. A common approach once you're this far is to make these behaviors configurable flags on your machine rather than hardcoded, so you can toggle "compatibility mode" per ROM.

### Milestone 5 — Real games, sound, and input
Once the test suite passes, try actual game ROMs (Pong, Space Invaders, Tetris, Brix — widely available as historical/public-domain CHIP-8 ROM archives). This is where your keypad mapping, delay timer, and sound timer all need to work together for the first time under real interactive conditions, not just a scripted test sequence.

**Expected output:** a fully playable, responsive game with correct-feeling timing and a working beep.

---

Good luck — and don't peek at reference C# CHIP-8 implementations until you've gotten your own IBM logo on screen. That moment is worth protecting.