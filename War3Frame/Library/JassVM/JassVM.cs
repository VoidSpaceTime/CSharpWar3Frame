using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace War3Frame
{
    public partial class War3
    {
        public class JassVM(nint realJassVM)
        {
            readonly nint RealJassVM = realJassVM;
            public bool IsAvailable => RealJassVM != 0;

            public static bool operator true(JassVM jassVM) => jassVM != null && jassVM.RealJassVM != 0;
            public static bool operator false(JassVM jassVM) => jassVM == null || jassVM.RealJassVM == 0;
            public static bool operator !(JassVM jassVM) => jassVM == null || jassVM.RealJassVM == 0;

            private static readonly Lazy<nint> CreateJassStringPtr = new(() => SelectVersion(new(V27A: 0x7F1540)));
            public uint CreateJassString(string str)
            {
                unsafe
                {
                    byte[] utf8Bytes = GetUtf8BytesWithNull(str);
                    fixed (byte* strPtr = utf8Bytes)
                    {
                        var func = (delegate* unmanaged[Thiscall]<nint, byte*, uint>)CreateJassStringPtr.Value;
                        return func(RealJassVM, strPtr);
                    }
                }
            }

            private static readonly Lazy<nint> DestroyJassStringPtr = new(() => SelectVersion(new(V27A: 0x7EC9B0)));
            public void DestroyJassString(uint i)
            {
                unsafe
                {
                    var func = (delegate* unmanaged[Thiscall]<nint, uint, void>)DestroyJassStringPtr.Value;
                    func(RealJassVM, i);
                }
            }

            public string GetJassString(uint i)
            {
                unsafe
                {
                    nint addr = *(nint*)(RealJassVM + 0x2874);
                    if (i >= *(uint*)(addr + 0x04))
                        return "";

                    addr = *(nint*)(addr + 0x08);
                    addr += (nint)i << 4;

                    addr = *(nint*)(addr + 0x08);
                    if (addr == 0)
                        return "";
                    addr = *(nint*)(addr + 0x1C);

                    return Marshal.PtrToStringUTF8(addr) ?? "";
                }
            }

            private static readonly Lazy<nint> CreateOpcodeIdPtr = new(() => SelectVersion(new(V27A: 0x7ECE50)));
            // pCreateFunction: 注册命名 Jass 函数，Dz ByCode 系列函数通过函数名查找，必须使用此接口
            private static readonly Lazy<nint> CreateFunctionPtr = new(() => SelectVersion(new(V27A: 0x7EC2D0)));
            public uint CreateOpcodeId(nint opCode)
            {
                unsafe
                {
                    var func = (delegate* unmanaged[Thiscall]<nint, nint, uint>)CreateOpcodeIdPtr.Value;
                    return func(RealJassVM, opCode);
                }
            }

            /// <summary>
            /// 注册一个具名 Jass 函数，对应 C++ CJassVirtualMachine::CreateFunction（偏移 0x7EC2D0）。
            /// Dz ByCode 系列函数通过函数名查找回调，必须使用此方法而非 CreateOpcodeId。
            /// 返回函数名的 HashId，即 Dz ByCode 参数所需的 code 值。
            /// </summary>
            private static readonly Dictionary<string, nint> PersistentFunctionNameAddresses = new();

            public uint CreateJassFunction(string name, nint opCode, int retType = 0)
            {
                unsafe
                {
                    // CreateFunction 会保存函数名指针；使用长期存活且不受 .NET GC 影响的非托管缓冲区。
                    nint namePtr;
                    lock (PersistentFunctionNameAddresses)
                    {
                        if (!PersistentFunctionNameAddresses.TryGetValue(name, out namePtr))
                        {
                            namePtr = Marshal.StringToCoTaskMemUTF8(name);
                            PersistentFunctionNameAddresses[name] = namePtr;
                        }
                    }

                    // void pCreateFunction(this, name, opCode, retType)
                    var func = (delegate* unmanaged[Thiscall]<nint, byte*, nint, int, void>)CreateFunctionPtr.Value;
                    func(RealJassVM, (byte*)namePtr, opCode, retType);
                }

                // 对应 C++ 中的 CreateJString(name)，保持名字字符串存活
                CreateJassString(name);

                // 返回函数名的 HashId（Dz ByCode 通过此 ID 查找命名函数）
                return GetJassHashedId(name);
            }

            public uint GetJassHashedId(string str)
            {
                unsafe
                {
                    uint hash = GetHashKey(str);
                    nint addr = *(nint*)(RealJassVM + 0x2858);
                    addr = *(nint*)(addr + 0x08);

                    uint hashMask = *(uint*)(addr + 0x34);
                    uint offset = (hashMask & hash) * 12 + 8;

                    addr = *(nint*)(addr + 0x2C);
                    addr = *(nint*)(addr + offset);

                    while (addr.ToInt32() > 0)
                    {
                        if (hash == *(uint*)(addr))
                        {
                            byte* namePtr = *(byte**)(addr + 0x14);
                            if (namePtr != null)
                            {
                                byte[] utf8Bytes = GetUtf8BytesWithNull(str);
                                fixed (byte* strPtr = utf8Bytes)
                                {
                                    if (CStringCompare(strPtr, namePtr))
                                    {
                                        return *(uint*)(addr + 0x18);
                                    }
                                }
                            }
                        }
                        addr = *(nint*)(addr + 0x08);
                    }
                    return 0;
                }
            }

            public string GetJassHashedStr(uint id)
            {
                unsafe
                {
                    nint addr = *(nint*)(RealJassVM + 0x2858);
                    addr = *(nint*)(addr + 0x08);

                    if (id >= *(uint*)(addr))
                        return "";

                    addr = *(nint*)(addr + 0x08);
                    addr = *(nint*)(addr + 0x04 * (int)id);
                    addr = *(nint*)(addr + 0x14);

                    return Marshal.PtrToStringUTF8(addr) ?? "";
                }
            }

            public nint GetJassRegVariable(byte i)
            {
                return RealJassVM + 0x50 + i * 0x28;
            }

            public (int type, uint value) GetJassRegVariableValue(byte i)
            {
                if (!TryGetJassRegVariableValue(i, out var type, out var value))
                {
                    throw new InvalidOperationException("当前 JassVM 不可用，无法读取寄存器值。");
                }

                return (type, value);
            }

            public bool TryGetJassRegVariableValue(byte i, out int type, out uint value)
            {
                type = 0;
                value = 0;
                if (RealJassVM == 0)
                {
                    return false;
                }

                unsafe
                {
                    nint t = GetJassRegVariable(i);
                    type = *(int*)(t + 0x1C);
                    value = *(uint*)(t + 0x20);
                    return true;
                }
            }

            private void SetHandleReference(nint handle, bool sub)
            {
                if (RealJassVM == 0)
                    return;

                unsafe
                {
                    nint target = *(nint*)(RealJassVM + 0x28A0);
                    nint handleContext = *(nint*)(RealJassVM + 0x28A4);
                    if (target == 0 || handleContext == 0)
                        return;

                    // War3 句柄引用函数为 fastcall（handle→ECX、sub→EDX、handleContext 在栈上）；
                    // .NET 10 x86 JIT 与 NativeAOT 都不支持 unmanaged[Fastcall]，经转换桩调用。
                    FastcallThunk.Call(target, handle, sub ? 1 : 0, handleContext);
                }
            }

            public void AddHandleReference(nint handle)
            {
                SetHandleReference(handle, false);
            }

            public void SubHandleReference(nint handle)
            {
                SetHandleReference(handle, true);
            }

            public uint GetHandleReference(nint handle)
            {
                if (RealJassVM == 0)
                    return 0;

                long raw = (long)handle;
                if (raw < 0x100000 || raw > 0x100000L + int.MaxValue)
                    return 0;

                unsafe
                {
                    var h = (uint)(raw - 0x100000);
                    nint handleContext = *(nint*)(RealJassVM + 0x28A4);
                    if (handleContext == 0)
                        return 0;

                    nint arrayPtr = *(nint*)handleContext;
                    if (arrayPtr == 0)
                        return 0;

                    int size = *(int*)(arrayPtr + 0x198);
                    if (size <= 0 || h >= (uint)size)
                        return 0;

                    nint objectsPtr = *(nint*)(arrayPtr + 0x19C);
                    if (objectsPtr == 0)
                        return 0;

                    nint objectPtr = objectsPtr + (nint)h * 12;
                    return *(uint*)objectPtr;
                }
            }
        }

        private static JassVM GetJassVM(int i = 1)
        {
            unsafe
            {
                nint jassEnvAddress = GetJassEnvAddress();
                if (jassEnvAddress == 0)
                {
                    return new JassVM(0);
                }

                nint addr = *(nint*)jassEnvAddress;
                if (addr == 0)
                {
                    return new JassVM(0);
                }

                addr = *(nint*)(addr + 0x14);
                if (addr == 0)
                {
                    return new JassVM(0);
                }

                addr = *(nint*)(addr + 0x90);
                if (addr == 0)
                {
                    return new JassVM(0);
                }

                return new JassVM(*(nint*)(addr + 0x04 * i));
            }
        }

        private static readonly Lazy<JassVM> MainJassVM = new(() => GetJassVM(1));
        private static JassVM GetMainJassVM()
        {
            return MainJassVM.Value;
        }

        private static bool TryGetCurrentJassVM(out JassVM vm)
        {
            unsafe
            {
                nint jassEnvAddress = GetJassEnvAddress();
                if (jassEnvAddress == 0)
                {
                    vm = new JassVM(0);
                    return false;
                }

                nint addr = *(nint*)jassEnvAddress;
                if (addr == 0)
                {
                    vm = new JassVM(0);
                    return false;
                }

                addr = *(nint*)(addr + 0x14);
                if (addr == 0)
                {
                    vm = new JassVM(0);
                    return false;
                }

                int i = *(int*)(addr + 0x14);
                if (i <= 0)
                {
                    vm = new JassVM(0);
                    return false;
                }

                addr = *(nint*)(addr + 0x0C);
                if (addr == 0)
                {
                    vm = new JassVM(0);
                    return false;
                }

                nint realJassVM = *(nint*)(addr + 0x04 * (i - 1));
                vm = new JassVM(realJassVM);
                return vm.IsAvailable;
            }
        }

        private static JassVM GetCurrentJassVM()
        {
            return TryGetCurrentJassVM(out var vm) ? vm : new JassVM(0);
        }

        public static void AddHandleReference(nint handle)
        {
            MainJassVM.Value.AddHandleReference(handle);
        }

        public static void SubHandleReference(nint handle)
        {
            MainJassVM.Value.SubHandleReference(handle);
        }

        /// <summary>读取句柄在主 JassVM 句柄表中的引用计数；用于客户端核对登记/注销是否生效；需在主线程且 War3 初始化后调用，非法/越界句柄或 VM 不可用时返回 0 且无副作用。</summary>
        public static uint GetHandleReference(nint handle)
        {
            return MainJassVM.Value.GetHandleReference(handle);
        }


    }
}
