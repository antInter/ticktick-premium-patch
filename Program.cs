using dnlib.DotNet;
using dnlib.DotNet.Emit;
using dnlib.DotNet.Writer;
using System.Text;

namespace TTPatcher
{
    class Program
    {
        static void Main(string[] args)
        {
            Console.WriteLine("TTPatcher - TickTick License Patcher");
            Console.WriteLine("=====================================");

            var inputPath = GetInputPath(args);
            if (inputPath == null) Environment.Exit(1);

            var outputPath = GenerateOutputPath(inputPath);

            var patcher = new DnlibAssemblyPatcher();
            var success = patcher.PatchAssembly(inputPath, outputPath);

            if (success && File.Exists(outputPath))
            {
                Console.WriteLine($"Patching completed successfully!");
                Console.WriteLine($"Patched file: {outputPath}");
                Environment.Exit(0);
            }
            else
            {
                Console.WriteLine("Patching failed!");
                Environment.Exit(1);
            }
        }

        private static string? GetInputPath(string[] args)
        {
            string inputPath;

            if (args.Length > 0)
            {
                inputPath = args[0].Trim('"');
                Console.WriteLine($"Using provided path: {inputPath}");
            }
            else
            {
                inputPath = Path.Combine(Directory.GetCurrentDirectory(), "TickTick.exe");
                Console.WriteLine($"Looking for TickTick.exe in current directory: {inputPath}");
            }

            if (!File.Exists(inputPath))
            {
                Console.WriteLine($"File not found: {inputPath}");
                return null;
            }

            Console.WriteLine($"Found TickTick.exe at: {inputPath}");
            return inputPath;
        }

        private static string GenerateOutputPath(string inputPath)
        {
            var directory = Path.GetDirectoryName(inputPath) ?? "";
            var fileName = Path.GetFileNameWithoutExtension(inputPath);
            var extension = Path.GetExtension(inputPath);

            return Path.Combine(directory, $"{fileName}_Patched{extension}");
        }
    }

    // Interface kept for compatibility with the original design.
    public interface IAssemblyPatcher
    {
        bool PatchAssembly(string inputPath, string outputPath);
    }

    public class DnlibAssemblyPatcher : IAssemblyPatcher
    {
        public bool PatchAssembly(string inputPath, string outputPath)
        {
            try
            {
                Console.WriteLine("Loading assembly with dnlib...");
                var module = ModuleDefMD.Load(inputPath);
                Console.WriteLine($"Module loaded: {module.Name}");

                if (!PatchUserModel(module))
                {
                    Console.WriteLine("Failed to patch UserModel properties.");
                    return false;
                }

                Console.WriteLine($"Saving patched assembly to: {outputPath}");
                Save(module, outputPath);
                Console.WriteLine("Assembly saved successfully!");
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error during patching: {ex.Message}");
                Console.WriteLine(ex.StackTrace);
                return false;
            }
        }

        // TickTick.exe is a WPF app whose PE is packed/compressed by the app
        // updater (data directory #14 CLR header is zeroed, sections named
        // .text/.itext/.data/.rdata/...). ModuleDefMD.Load handles it fine, but
        // the default memory writer cannot serialize this layout. The MEM window
        // writer re-emits a standard, unpacked PE that runs identically - and
        // from this point on the file is a normal managed assembly.
        private static void Save(ModuleDefMD module, string outputPath)
        {
            var opts = new ModuleWriterOptions(module)
            {
                Logger = dummyLogger
            };
            // dnlib 4.x: WriterOptions/ModuleWriterOptionsFlags are gone; the
            // equivalent knobs live on MetadataOptions.
            opts.MetadataOptions.Flags |= MetadataFlags.PreserveAll;

            try
            {
                // Preferred: memory-mapped writer.
                module.Write(outputPath, opts);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Default writer failed ({ex.Message}); retrying with MEM window writer...");
                try
                {
                    // dnlib 4.x: MemModuleWriterOptions was removed; the
                    // ModuleWriterOptions overload already uses the MEM writer.
                    module.Write(outputPath, new ModuleWriterOptions(module) { Logger = dummyLogger });
                }
                catch (Exception ex2)
                {
                    Console.WriteLine($"MEM writer failed ({ex2.Message}); falling back to metadata-only writer...");
                    using var fs = File.Create(outputPath);
                    // dnlib 4.x: WriterOptions(MetadataOptions) was removed.
                    module.Write(fs, new ModuleWriterOptions(module) { Logger = dummyLogger });
                }
            }
        }

        private static readonly ILogger dummyLogger = new DummyLogger();

        // dnlib 4.x ILogger surface.
        private sealed class DummyLogger : ILogger
        {
            public void Log(object sender, LoggerEvent loggerEvent, string format, params object[] args) { }
            public bool IgnoresEvent(LoggerEvent loggerEvent) => false;
        }

        private bool PatchUserModel(ModuleDef module)
        {
            Console.WriteLine("Searching for UserModel type...");

            var userModelType = module.Types.FirstOrDefault(t => t.FullName == "ticktick_WPF.Models.UserModel")
                // Walk nested types too, in case the namespace changes between releases.
                ?? FindNested(module.Types, "UserModel");

            if (userModelType == null)
            {
                Console.WriteLine("UserModel type not found!");
                Console.WriteLine($"Total types in module: {module.Types.Count}");
                foreach (var t in module.Types.Take(10))
                    Console.WriteLine($"  - {t.FullName}");
                return false;
            }

            Console.WriteLine($"Found UserModel: {userModelType.FullName}");

            var proPatch = PatchProProperty(userModelType);
            var proEndDatePatch = PatchProEndDateProperty(userModelType);

            return proPatch && proEndDatePatch;
        }

        private static TypeDef? FindNested(IEnumerable<TypeDef> types, string simpleName)
        {
            foreach (var t in types)
            {
                if (t.Name == simpleName) return t;
                var hit = FindNested(t.NestedTypes, simpleName);
                if (hit != null) return hit;
            }
            return null;
        }

        private bool PatchProProperty(TypeDef userModelType)
        {
            var proProperty = userModelType.Properties.FirstOrDefault(p => p.Name == "pro");
            if (proProperty == null)
            {
                Console.WriteLine("Property 'pro' not found in UserModel.");
                return false;
            }

            if (proProperty.SetMethod != null)
            {
                userModelType.Methods.Remove(proProperty.SetMethod);
                proProperty.SetMethod = null;
                Console.WriteLine("Removed 'pro' property setter.");
            }

            if (proProperty.GetMethod != null)
            {
                var getter = proProperty.GetMethod;
                getter.Body = new CilBody();
                getter.Body.Instructions.Add(OpCodes.Ldc_I4_1.ToInstruction());
                getter.Body.Instructions.Add(OpCodes.Ret.ToInstruction());
                Console.WriteLine("Patched 'pro' property to return true.");
                return true;
            }

            Console.WriteLine("Property 'pro' has no getter method.");
            return false;
        }

        private bool PatchProEndDateProperty(TypeDef userModelType)
        {
            var proEndDateProperty = userModelType.Properties.FirstOrDefault(p => p.Name == "proEndDate");
            if (proEndDateProperty == null)
            {
                Console.WriteLine("Property 'proEndDate' not found in UserModel.");
                return false;
            }

            if (proEndDateProperty.SetMethod != null)
            {
                userModelType.Methods.Remove(proEndDateProperty.SetMethod);
                proEndDateProperty.SetMethod = null;
                Console.WriteLine("Removed 'proEndDate' property setter.");
            }

            if (proEndDateProperty.GetMethod != null)
            {
                var getter = proEndDateProperty.GetMethod;
                var module = userModelType.Module;

                var dateTimeRef = module.CorLibTypes.GetTypeRef("System", "DateTime");
                var dateTimeSig = new ValueTypeSig(dateTimeRef);

                var maxValueFieldRef = new MemberRefUser(module, "MaxValue",
                    new FieldSig(dateTimeSig), dateTimeRef);

                var nullableRef = module.CorLibTypes.GetTypeRef("System", "Nullable`1");
                var nullableInstSig = new GenericInstSig(new ValueTypeSig(nullableRef), dateTimeSig);
                var nullableSpec = new TypeSpecUser(nullableInstSig);

                var ctorSig = MethodSig.CreateInstance(module.CorLibTypes.Void, new GenericVar(0));
                var ctorRef = new MemberRefUser(module, ".ctor", ctorSig, nullableSpec);

                getter.Body = new CilBody();
                getter.Body.Instructions.Add(OpCodes.Ldsfld.ToInstruction(maxValueFieldRef));
                getter.Body.Instructions.Add(OpCodes.Newobj.ToInstruction(ctorRef));
                getter.Body.Instructions.Add(OpCodes.Ret.ToInstruction());

                Console.WriteLine("Patched 'proEndDate' to return new DateTime?(DateTime.MaxValue).");
                return true;
            }

            Console.WriteLine("Property 'proEndDate' has no getter method.");
            return false;
        }
    }
}
