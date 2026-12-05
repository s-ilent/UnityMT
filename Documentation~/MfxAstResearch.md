# DD119 — MFX shader AST evidence

Research checkpoint following UnityMT 0.4.84; no importer changes in this checkpoint.

## Inputs

- Original supplied PC `DDOShaderPackage.mfx`, SHA256 `0a93cc47ca84fa686b734da6c1c0ee82d4b5787d1a716aa127c0f290a178d5ef`.
- Extracted PS4 debug ELF, SHA256 `4236f598acc8f15893181455ed195e39dfa4dbfda4eeda8b56fcbd82312c63c0` (v02020005, 2016-12-21).
- Independent probe: `python audit_mfx_ast.py DDOShaderPackage.mfx`.

## Executable evidence

Symbol table addresses (ELF virtual addresses, not offsets):

- `rShader2::load(MtStream&)` 0x11dff10. At 0x11dff70 compares magic 0x0058464d; at 0x11dff80 compares version 0x4035; at 0x11dff90 compares 0x21. These match PC bytes. Relocates pointers against the file base. PS4 offset entries are 64-bit, whereas PC entries are 32-bit.
- `rShader2::mapStatement(void*)` 0x11dfc10. At 0x11dfc44 masks low four bits for dispatch; recursive relocation of child pointers, block arrays, and for-loop arrays. DWARF `STATEMENT_TYPE` DIE 0x26d941b8; `ST_BASE` 0xe27290; `ST_EXPRESSION` 0xe27334; `FUNCTION` 0xe27140.
- `rShaderPackage::load(MtStream&)` 0x136af00. Reads 40-byte header, compares SPK magic at 0x136af44 and version 0x24 at 0x136af6d. Separate compiled-resource path.
- `sShader2::createShaderKey` 0x127e3c0, `calcShaderID` 0x127e170, `requestShader` 0x127d6b0, `createShader` 0x127c7a0, `createVertexShader` 0x1280dd0, `createPixelShader` 0x1280e30. Names establish shader key / request / creation infrastructure, not proof of runtime compilation.
- `SHADER_CODE` DIE 0xe2694a: compiled bit, register count, code size, CRC, code pointer.

## Observed PC function framing

At function record +24, word0: argument count bits 0..7, local count bits 8..19, immediate word count bits 20..31. At +28, word1: object count bits 0..9, dependency count bits 10..18, remaining flags. At +36 through +52: five absolute 32-bit section offsets, in order locals, immediates, statement root, objects, dependencies. Locals have 28-byte base descriptors, with possible extra data before immediates; argument count is a subset of locals. Immediate table has exactly 4 bytes per word; object and dependency tables have 16-bit record indices, independently 4-byte aligned. Every index in the supplied package resolves to a valid record. All statement roots are blocks.

Statement header low nibble (DWARF enum): 1 block, 2 declaration, 3 expression, 4 if, 5 while, 6 for, 7 do, 8 switch, 9 case, 10 break, 11 return, 12 continue, 13 discard. PC uses a 4-byte header followed by 32-bit offsets, not PS4's padded 64-bit pointer representation. Block count = header >> 16. Expression token count = header >> 4. For has two pointers plus initializer count (bits 16..23) and iterator count (24..31). Null child offset is absent. Traverse bounded non-null offsets; reject cycles, aliasing, gaps and overlaps for the observed corpus.

Expression token low nibble (SEQUENCE_TYPE DIE 0x26d93cc4): 1 variable, 2 operator, 3 subscript, 4 immediate, 5 function, 6 member function, 7 intrinsic, 8 cast, 9 struct cast, 10 construct, 11 member, 12 system, 13 default argument, 14 immediate construct. Operator enum DIE 0x26d94052. SQ_VARIABLE DIE 0x26d9534d: cbuffer bits 4..19, variable bits 20..31. SQ_OPERATOR DIE 0x26d9538a: argument_num bits 4..15, optype bits 16..31. SQ_MEMBER DIE 0x26d95459: member bits 4..15, hstruct bits 16..31. Full expression semantics remain to be decoded.

## Observed results

- 1815/1815 function bodies, 488884/488884 bytes exactly accounted for.
- 22704 statements, including 12550 expressions and 77759 expression tokens.
- 8931 local descriptors (3735 arguments), 9195 immediate words, 6027 object indices, 2391 dependency indices.
- Statement counts: block 2476, declaration 5196, expression 12550, if 599, while 2, for 69, switch 5, case 39, break 41, return 1714, discard 13. No do/continue observed.
- FTransparencyAlpha uses MATERIAL_CONTEXT (record 132) and CBMaterial (record 526). Its return expression consists of four words: 00000001, 008400fb, 001020e1, 002a0002. Inferred postfix expression: local 0 member 15 (transparency), CBMaterial member 1 (fTransparency), multiply (operator 42). Equivalent candidate HLSL expression `context.transparency * fTransparency`.
- FAlbedoMap object links: MATERIAL_CONTEXT, tAlbedoMap, SSAlbedoMap, FUVAlbedoMap, $Globals. Dependency links: tAlbedoMap, FUVAlbedoMap.

## Next

Implement bounded AST and token ingestion in the persistent MFX source graph, preserving names, original words, object/dependency links and offsets. Decode expressions and intrinsic IDs before attempting HLSL emission. Validate against small function examples and then full functions. Do not assume PS4 pointer layout is directly serialized in PC files or that source reconstruction implies rendering parity. No C# compilation or Unity run performed in this research checkpoint.
