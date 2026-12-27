using System;
using System.Runtime.InteropServices;
using System.Threading;

sealed unsafe partial class Renderer
{
    // One off-screen direct queue. UpdateLayeredWindow needs a CPU bitmap, so finish the
    // copy before handing it to GDI and reusing the allocator, upload data or RTV.
    sealed class D3D12 : IDisposable
    {
        [DllImport("d3d12.dll")] static extern int D3D12CreateDevice(IntPtr adapter, int level, ref Guid id, out IntPtr device);
        [DllImport("d3d12.dll")] static extern int D3D12SerializeRootSignature(Root* desc, int version, out IntPtr code, out IntPtr error);
        [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(ref Guid id, out IntPtr factory);

        // d3d12.h, 64-bit Windows ABI. The two root descriptors bind b0 and b1 directly.
        [StructLayout(LayoutKind.Explicit, Size = 32)]
        struct Parameter
        {
            [FieldOffset(0)] public int type;
            [FieldOffset(8)] public int register;
        }
        struct Root { public int count; public Parameter* parameters; public int samplers; public IntPtr sampler; public int flags; }
        struct Code { public IntPtr ptr, size; public Code(IntPtr blob) { ptr = Ptr(blob); size = Size(blob); } }
        [StructLayout(LayoutKind.Sequential, Size = 328)]
        struct Blend
        {
            public int coverage, independent, enabled, logic, src, dst, op, srcA, dstA, opA, logicOp, mask;
        }
        [StructLayout(LayoutKind.Sequential, Size = 44)]
        struct Raster { public int fill, cull, front, bias; public float clamp, slope; public int clip; }
        struct Stencil { public int fail, depthFail, pass, func; }
        struct Depth { public int enable, write, func, stencil, masks; public Stencil front, back; }
        [StructLayout(LayoutKind.Sequential, Size = 32)] struct StreamOutput { public IntPtr entries; }
        // D3D12_INPUT_LAYOUT_DESC includes 4 bytes of trailing padding on Win64.
        struct InputLayout { public IntPtr elements; public int count; }
        struct Pipeline
        {
            public IntPtr root;
            public Code vs, ps, ds, hs, gs;
            public StreamOutput stream;
            public Blend blend;
            public uint mask;
            public Raster raster;
            public Depth depth;
            public InputLayout layout;
            public int stripCut, topology, count;
            public fixed int formats[8];
            public int depthFormat, samples, quality, node;
            public IntPtr cache, cacheSize;
            public int flags;
        }
        struct Heap { public int type, page, pool, creation, visible; }
        struct Resource
        {
            public int dimension;
            public ulong alignment, width;
            public int height;
            public ushort depth, mips;
            public int format, samples, quality, layout, flags;
        }
        struct Barrier { public int type, flags; public IntPtr resource; public uint sub; public int before, after; }
        struct Location { public IntPtr resource; public int type; public ulong offset; public int format, w, h, depth, pitch; }
        struct Box { public int left, top, front, right, bottom, back; }
        // The minimum hardware feature level is independent of the D3D12 API version.
        const int FeatureLevel11 = 0xb000;
        const int Bgra = 87, RenderTarget = 4, CopySource = 0x800, CopyDest = 0x400, GenericRead = 0xac3;
        const int DataStart = 512; // sizeof(Uniforms) rounded up to the next 256-byte CBV boundary
        IntPtr dev, queue, allocator, list, fence, heap, rtv, root, cat, glow, upload, texture, readback;
        int width, height, uploadBytes;
        ulong serial;
        bool pending;
        readonly bool warp;
        readonly AutoResetEvent ready = new AutoResetEvent(false);

        public static void CheckLayout()
        {
            if (IntPtr.Size != 8 || sizeof(Parameter) != 32 || sizeof(Root) != 40 || sizeof(Pipeline) != 656 ||
                Marshal.OffsetOf(typeof(Pipeline), "formats").ToInt32() != 580 ||
                sizeof(Resource) != 56 || sizeof(Barrier) != 32 || sizeof(Location) != 48 ||
                sizeof(Uniforms) != 304 || sizeof(Prim) != 96 || sizeof(Spark) != 48)
                throw new NotSupportedException(Lang.L("error.graphics64"));
        }

        public D3D12(bool warp)
        {
            this.warp = warp;
            try { CheckLayout(); Init(); }
            catch { Dispose(); throw; }
        }
        void Init()
        {
            IntPtr adapter = IntPtr.Zero, factory = IntPtr.Zero;
            var iid = new Guid("189819f1-1db6-4b57-be54-1821339b85f7");
            try
            {
                if (warp) // CI can explicitly require D3D12 WARP on a machine without a physical GPU.
                {
                    var fid = new Guid("1bc6ea02-ef36-464f-bf0c-21ca39e5168a");
                    Ok(CreateDXGIFactory1(ref fid, out factory), "DXGI factory");
                    var aid = new Guid("29038f61-3839-4626-91fd-086879011a05");
                    IntPtr a;
                    Ok(((delegate* unmanaged[Stdcall]<IntPtr, Guid*, IntPtr*, int>)Fn(factory, 27))(factory, &aid, &a), "EnumWarpAdapter");
                    adapter = a;
                }
                Ok(D3D12CreateDevice(adapter, FeatureLevel11, ref iid, out dev), "D3D12CreateDevice");
            }
            finally { Release(ref adapter); Release(ref factory); }

            IntPtr obj;
            int* desc = stackalloc int[4]; desc[0] = desc[1] = desc[2] = desc[3] = 0;
            iid = new Guid("0ec870a6-5d7e-4c22-8cfc-5baae07616ed");
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, int*, Guid*, IntPtr*, int>)Fn(dev, 8))(dev, desc, &iid, &obj), "CreateCommandQueue"); queue = obj;
            iid = new Guid("6102dee4-af59-4b09-b999-b44d73f09b24");
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, int, Guid*, IntPtr*, int>)Fn(dev, 9))(dev, 0, &iid, &obj), "CreateCommandAllocator"); allocator = obj;
            iid = new Guid("5b160d0f-ac1b-4185-8ba8-b3ae42a5a455");
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, int, int, IntPtr, IntPtr, Guid*, IntPtr*, int>)Fn(dev, 12))
                (dev, 0, 0, allocator, IntPtr.Zero, &iid, &obj), "CreateCommandList"); list = obj;
            Close();
            iid = new Guid("0a753dcf-c4d8-4b91-adf6-be5a60d95a76");
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, ulong, int, Guid*, IntPtr*, int>)Fn(dev, 36))(dev, 0, 0, &iid, &obj), "CreateFence"); fence = obj;
            desc[0] = 2; desc[1] = 1; // one non-shader-visible RTV
            iid = new Guid("8efb471d-616c-4f49-90f7-127bb763fa51");
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, int*, Guid*, IntPtr*, int>)Fn(dev, 14))(dev, desc, &iid, &obj), "CreateDescriptorHeap"); heap = obj;
            ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, IntPtr>)Fn(heap, 9))(heap, &obj); rtv = obj;

            Parameter* table = stackalloc Parameter[2];
            table[0] = new Parameter { type = 2 }; table[1] = new Parameter { type = 2, register = 1 };
            var signature = new Root { count = 2, parameters = table };
            int hr = D3D12SerializeRootSignature(&signature, 1, out var code, out var error);
            try
            {
                Ok(hr, "D3D12SerializeRootSignature");
                iid = new Guid("c54a6b66-72df-4ee8-8be5-a946a1429214");
                Ok(((delegate* unmanaged[Stdcall]<IntPtr, int, IntPtr, IntPtr, Guid*, IntPtr*, int>)Fn(dev, 16))
                    (dev, 0, Ptr(code), Size(code), &iid, &obj), "CreateRootSignature"); root = obj;
            }
            finally { Release(ref code); Release(ref error); }
            cat = MakePipeline("cat.hlsl", false);
            glow = MakePipeline("sparks.hlsl", true);
        }

        IntPtr MakePipeline(string file, bool particles)
        {
            IntPtr v = IntPtr.Zero, p = IntPtr.Zero, obj;
            try
            {
                v = Compile(file, "vs", "vs_5_1"); p = Compile(file, "fs", "ps_5_1");
                var keep = new Stencil { fail = 1, depthFail = 1, pass = 1, func = 8 };
                var desc = new Pipeline {
                    root = root, vs = new Code(v), ps = new Code(p), mask = uint.MaxValue,
                    blend = new Blend { enabled = particles ? 1 : 0, src = 2, dst = 6, op = 1, srcA = 2, dstA = 6, opA = 1, mask = 15 },
                    raster = new Raster { fill = 3, cull = 1, clip = 1 },
                    depth = new Depth { func = 8, front = keep, back = keep, masks = 65535 },
                    topology = 3, count = 1, samples = 1
                };
                desc.formats[0] = Bgra;
                var iid = new Guid("765a30f3-f624-4c6f-a828-ace948622445");
                Ok(((delegate* unmanaged[Stdcall]<IntPtr, Pipeline*, Guid*, IntPtr*, int>)Fn(dev, 10))
                    (dev, &desc, &iid, &obj), "CreateGraphicsPipelineState " + file);
                return obj;
            }
            finally { Release(ref v); Release(ref p); }
        }
        IntPtr Allocate(int type, int state, int w, int h = 0)
        {
            var hp = new Heap { type = type, creation = 1, visible = 1 };
            var d = new Resource { dimension = h == 0 ? 1 : 3, width = (ulong)w, height = Math.Max(1, h),
                depth = 1, mips = 1, format = h == 0 ? 0 : Bgra, samples = 1, layout = h == 0 ? 1 : 0, flags = h == 0 ? 0 : 1 };
            var iid = new Guid("696442be-a72e-4059-bc79-5b5c98040fad");
            IntPtr obj;
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, Heap*, int, Resource*, int, IntPtr, Guid*, IntPtr*, int>)Fn(dev, 27))
                (dev, &hp, 0, &d, state, IntPtr.Zero, &iid, &obj), "CreateCommittedResource");
            return obj;
        }
        byte* Map(IntPtr resource, int size)
        {
            IntPtr* range = stackalloc IntPtr[2]; range[0] = IntPtr.Zero; range[1] = (IntPtr)size; byte* data;
            int hr = ((delegate* unmanaged[Stdcall]<IntPtr, int, IntPtr*, byte**, int>)Fn(resource, 8))(resource, 0, range, &data);
            if (hr < 0)
            {
                int reason = ((delegate* unmanaged[Stdcall]<IntPtr, int>)Fn(dev, 37))(dev); // GetDeviceRemovedReason
                Ok(hr, $"Map {(resource == upload ? "upload" : "readback")} (frame {serial}, device 0x{reason:X8})");
            }
            return data;
        }
        static void Unmap(IntPtr resource, int written)
        {
            IntPtr* range = stackalloc IntPtr[2]; range[0] = IntPtr.Zero; range[1] = (IntPtr)written;
            ((delegate* unmanaged[Stdcall]<IntPtr, int, IntPtr*, void>)Fn(resource, 9))(resource, 0, range);
        }
        void Transition(int before, int after)
        {
            var b = new Barrier { resource = texture, sub = uint.MaxValue, before = before, after = after };
            ((delegate* unmanaged[Stdcall]<IntPtr, int, Barrier*, void>)Fn(list, 26))(list, 1, &b);
        }
        void Close() => Ok(((delegate* unmanaged[Stdcall]<IntPtr, int>)Fn(list, 9))(list), "CommandList.Close");
        void Submit()
        {
            Close(); var cmd = list;
            ((delegate* unmanaged[Stdcall]<IntPtr, int, IntPtr*, void>)Fn(queue, 10))(queue, 1, &cmd);
            pending = true;
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, ulong, int>)Fn(queue, 14))(queue, fence, ++serial), "Signal");
            var completed = (delegate* unmanaged[Stdcall]<IntPtr, ulong>)Fn(fence, 8);
            if (completed(fence) < serial)
            {
                Ok(((delegate* unmanaged[Stdcall]<IntPtr, ulong, IntPtr, int>)Fn(fence, 9))
                    (fence, serial, ready.SafeWaitHandle.DangerousGetHandle()), "SetEventOnCompletion");
                // WARP's first software draw can exceed five seconds on hosted Windows runners.
                int timeoutMs = warp && serial == 1 ? 30000 : 5000;
                if (!ready.WaitOne(timeoutMs))
                    throw new InvalidOperationException($"{Lang.L("error.gpuTimeout")} (frame {serial}, {timeoutMs} ms)");
            }
            pending = false;
            if (completed(fence) != serial) throw new InvalidOperationException(Lang.L("error.gpuLost"));
        }

        public void Render(Surface to, Uniforms u, void* data, int count, bool particles)
        {
            int w = to.w, h = to.h, pitch = (w*4 + 255) & ~255;
            if (w > width || h > height)
            {
                width = Math.Max(width, (w + 63) & ~63); height = Math.Max(height, (h + 63) & ~63);
                Release(ref texture); Release(ref readback);
                texture = Allocate(1, RenderTarget, width, height);
                readback = Allocate(3, CopyDest, width * height * 4);
                ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, IntPtr, void>)Fn(dev, 20))(dev, texture, IntPtr.Zero, rtv);
            }
            int size = count * (particles ? sizeof(Spark) : sizeof(Prim));
            if (size + DataStart > uploadBytes)
            {
                Release(ref upload);
                uploadBytes = DataStart + Math.Max(1, (size + sizeof(Spark)*Batch - 1)/(sizeof(Spark)*Batch)) * sizeof(Spark)*Batch;
                upload = Allocate(2, GenericRead, uploadBytes);
            }
            byte* ptr = Map(upload, 0);
            *(Uniforms*)ptr = u;
            System.Buffer.MemoryCopy(data, ptr + DataStart, uploadBytes - DataStart, size);
            Unmap(upload, DataStart + size);
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, int>)Fn(allocator, 8))(allocator), "Allocator.Reset");
            Ok(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, int>)Fn(list, 10))(list, allocator, particles ? glow : cat), "CommandList.Reset");
            var viewport = new Viewport { w = w, h = h, max = 1 };
            var clip = new Native.RECT { r = w, b = h };
            var handle = rtv;
            ((delegate* unmanaged[Stdcall]<IntPtr, int, Viewport*, void>)Fn(list, 21))(list, 1, &viewport);
            ((delegate* unmanaged[Stdcall]<IntPtr, int, Native.RECT*, void>)Fn(list, 22))(list, 1, &clip);
            // OMSetRenderTargets and ClearRenderTargetView take CPU handles by value.
            ((delegate* unmanaged[Stdcall]<IntPtr, int, IntPtr*, int, IntPtr, void>)Fn(list, 46))(list, 1, &handle, 0, IntPtr.Zero);
            if (particles)
            {
                var clear = new V4();
                ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, V4*, int, Native.RECT*, void>)Fn(list, 48))(list, handle, &clear, 1, &clip);
            }
            ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, void>)Fn(list, 30))(list, root);
            ((delegate* unmanaged[Stdcall]<IntPtr, int, void>)Fn(list, 20))(list, particles ? 5 : 4);
            ulong address = ((delegate* unmanaged[Stdcall]<IntPtr, ulong>)Fn(upload, 11))(upload);
            // SetGraphicsRootConstantBufferView. Each instance batch starts on a 256-byte boundary.
            var bind = (delegate* unmanaged[Stdcall]<IntPtr, int, ulong, void>)Fn(list, 38);
            bind(list, 0, address);
            int instances = particles ? count : 1;
            for (int i = 0; i < instances; i += Batch)
            {
                bind(list, 1, address + DataStart + (ulong)(i*sizeof(Spark)));
                ((delegate* unmanaged[Stdcall]<IntPtr, int, int, int, int, void>)Fn(list, 12))(list, particles ? 4 : 3, Math.Min(Batch, instances-i), 0, 0);
            }
            Transition(RenderTarget, CopySource);
            var src = new Location { resource = texture };
            var dst = new Location { resource = readback, type = 1, format = Bgra, w = w, h = h, depth = 1, pitch = pitch };
            var box = new Box { right = w, bottom = h, back = 1 };
            ((delegate* unmanaged[Stdcall]<IntPtr, Location*, int, int, int, Location*, Box*, void>)Fn(list, 16))(list, &dst, 0, 0, 0, &src, &box);
            Transition(CopySource, RenderTarget);
            Submit();
            byte* result = Map(readback, pitch*h);
            for (int y = 0; y < h; y++) System.Buffer.MemoryCopy(result + y*pitch, (byte*)to.bits + y*w*4, w*4, w*4);
            Unmap(readback, 0);
        }
        public void Dispose()
        {
            // A timeout does not retire the commands. Keep their resources alive until
            // the fence completes (or device removal sets the fence to UINT64_MAX).
            if (pending && ((delegate* unmanaged[Stdcall]<IntPtr, ulong>)Fn(fence, 8))(fence) < serial)
            {
                // A failed Signal or SetEventOnCompletion may leave no notification.
                // Recheck for device removal without occupying a worker thread.
                ThreadPool.RegisterWaitForSingleObject(ready, (_, expired) => Dispose(), null, 5000, true);
                return;
            }
            Release(ref list); Release(ref allocator); Release(ref cat); Release(ref glow); Release(ref root);
            Release(ref upload); Release(ref readback); Release(ref texture); Release(ref heap);
            Release(ref fence); Release(ref queue); Release(ref dev); ready.Dispose();
        }
    }
    internal static void CheckD3D12Layout() => D3D12.CheckLayout();
}
