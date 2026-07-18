using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using chip.domain;


class ChipEight
{
    public static void Main(string[] args)
    {

        byte[] file = File.ReadAllBytes(args[0]);
        int[] registers = new int[16];
        int i = 0;

        int pc = 0;
        do
        {
            // fetch
            string hex = BitConverter.ToString(file, pc, 2).Replace("-", "");

            // pc advance
            pc += 2;

            // decode
            Instruction instruction = Instruction.Get(hex);
            instruction.Execute(registers, ref i, ref pc);

            // debug 
            foreach (var (register, index) in registers.Select((value, i ) => (value, i)))
            {
                Console.WriteLine($"registers[{i}] : {register}");
            }
            Console.WriteLine($"I : {i}");
            Console.WriteLine($"PC : {pc}");


        } while (pc < file.Length);

    }


}