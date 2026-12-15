using System;
using System.Collections.Generic;
using System.Linq;
using Mono.Cecil;

namespace ProjectOrbitalRing
{
    public static class Preloader
    {
        public static IEnumerable<string> TargetDLLs { get; } = new[] { "Assembly-CSharp.dll" };

        public static void Patch(AssemblyDefinition assembly)
        {
            ModuleDefinition module = assembly.MainModule;
            TypeDefinition veins = module.GetType("EVeinType");
            TypeDefinition ammo = module.GetType("EAmmoType");
            var max = veins.Fields.SingleOrDefault(f => f.Name == "Max" && Equals(f.Constant, (byte)15));
            if (max != null) veins.Fields.Remove(max);

            AddLiteral(veins, "Graphite", 15);
            AddLiteral(veins, "DeepMagma", 16);
            AddLiteral(veins, "Radioactive", 17);
            AddLiteral(veins, "IronPyrite", 18);
            AddLiteral(veins, "Ice", 19);
            AddLiteral(ammo, "LocalPlasma", 7);

            TypeDefinition planet = module.GetType("PlanetData");
            AddField(planet, "birthResourcePoint0", "birthResourcePoint2");
            AddField(planet, "birthResourcePoint0", "birthResourcePoint3");
            AddField(planet, "birthResourcePoint0", "birthResourcePoint4");
            AddField(module.GetType("GameDesc"), "isSandboxMode", "isFastStartMode");
        }

        private static void AddLiteral(TypeDefinition type, string name, byte value)
        {
            if (type.Fields.Single(f => f.Name == "value__").FieldType.MetadataType != MetadataType.Byte)
                throw new InvalidOperationException($"Expected byte enum {type.FullName}");

            var existing = type.Fields.SingleOrDefault(f => f.Name == name || Equals(f.Constant, value));
            if (existing != null)
            {
                if (existing.Name == name && existing.IsLiteral && Equals(existing.Constant, value)) return;
                throw new InvalidOperationException($"Conflicting enum member {type.FullName}.{name} = {value}");
            }

            const FieldAttributes attributes = FieldAttributes.Static | FieldAttributes.Literal |
                                               FieldAttributes.Public | FieldAttributes.HasDefault;
            type.Fields.Add(new FieldDefinition(name, attributes, type) { Constant = value });
        }

        private static void AddField(TypeDefinition type, string source, string name)
        {
            var template = type.Fields.Single(f => f.Name == source);
            var existing = type.Fields.SingleOrDefault(f => f.Name == name);
            if (existing == null)
                type.Fields.Add(new FieldDefinition(name, template.Attributes, template.FieldType));
            else if (existing.FieldType.FullName != template.FieldType.FullName || !existing.IsPublic || existing.IsStatic)
                throw new InvalidOperationException($"Conflicting field {type.FullName}.{name}");
        }
    }
}
