# SG-8
SG-8 is a 16-bit processor created in the sole language of C# (.NET). Here contains the utilities to create such programs. 
To run SG-8 binaries, install [SGVM](https://github.com/SGCoder1/SGVM/releases/tag/v0.1.0) first.

# Programming
The utilities here are the assembler and the compiler which can be downloaded [here]().
Below is a hello world program in SG-8 assembly.

```
.section .data:
	.global .main
	lstr db "Hello!\n"
	rstr db "World"
.end

.section .text:

	.main:
		mv so, 1              ; sys_write
		mv st, 16             ; stdout
		mv sv, [lstr]
		sysexec
	
		mv sv, [rstr]
		sysexec
	
		mv so, 2              ; sys_read
		mv st, 0              ; reset to 0: not needed
		sysexec
		
		mv so, 0x50           ; sys_ret
		mv sv, 0              ; exit code 0 (success)
		sysexec
		ret	                  ; Call base kernel one more time
.end
```