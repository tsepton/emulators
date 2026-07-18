using System.Text.RegularExpressions;

namespace chip.domain;


public abstract class Instruction
{
    protected ushort value;

    public required string Hex
    {
        get;
        init
        {
            field = value;
            this.value = Convert.ToUInt16(value, 16);
        }
    }

    public abstract string Category { get; }

    public abstract void Execute(int[] registers, ref int i, ref int pc);

    public static Instruction Get(string hex)
    {
        ushort opcode = Convert.ToUInt16(hex, 16);

        var firstNibble = opcode >> 12 & 0xF;
        var lastNibble = opcode & 0xF;

        return firstNibble switch
        {
            0x0 => new ClearScreen { Hex = hex },
            0x1 => new Jump { Hex = hex },
            0x6 => new Set { Hex = hex },
            0xA => new SetI { Hex = hex },
            0xD => new DrawOnScreen { Hex = hex },
            // TODO incomplete . Is there a way to force the compiler to fail here if not complete ?
            _ => throw new InvalidDataException($"{hex} is not a valid CHIP-8 instruction")
        };
    }

}


public class ClearScreen : Instruction
{
    // 00E0

    public override string Category => "Display";

    public override void Execute(int[] registers, ref int i, ref int pc)
    {
        Console.WriteLine("ClearScreen - Display is not yet implemented");
    }
}

public class Set : Instruction
{
    // 6XNN

    public override string Category => "Const";

    public override void Execute(int[] registers, ref int i, ref int pc)
    {
        // 6XNN -> Set VX = NN.
        int vIndex = (value >> 8) & 0x0F;
        int nnValue = value & 0x00FF;
        registers[vIndex] = nnValue;
    }


}

public class SetI : Instruction
{
    // ANNN

    public override string Category => "MEM";

    public override void Execute(int[] registers, ref int i, ref int pc)
    {
        // Set I = NNN
        int nnnValue = value & 0x0FFF;
        i = nnnValue;
    }
}

public class DrawOnScreen : Instruction
{
    // DXYN

    public override string Category => "Display";

    public override void Execute(int[] registers, ref int i, ref int pc)
    {
        // TODO
        Console.WriteLine("DrawOnScreen - Display is not yet implemented");
    }
}

public class Jump : Instruction
{
    // 1NNN

    public override string Category => "Flow";

    public override void Execute(int[] registers, ref int i, ref int pc)
    {
        // Jump to address NNN 
        pc = value & 0x0FFF;
    }
}

