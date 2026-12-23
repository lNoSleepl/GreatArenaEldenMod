// Great Battle offline renderer, loaded by me3. Build with the x64 MSVC tools:
// cl /std:c++17 /EHsc /MT /O2 /LD WaveDX.cpp /link /out:WaveDX.dll
#include <windows.h>
#include <dxgi1_4.h>
#include <d3d12.h>
#include <d3dcompiler.h>
#include <wrl/client.h>
#include <cstdio>
#include <cstring>
#include <new>
#pragma comment(lib,"dxgi")
#pragma comment(lib,"d3d12")
#pragma comment(lib,"d3dcompiler")
#pragma comment(lib,"user32")
using Microsoft::WRL::ComPtr;
constexpr UINT capacity=330*110*4;
struct Packet {
    volatile LONG serial;
    volatile DWORD tick;
    volatile UINT w,h,opacity;
    volatile DWORD ack;
    UINT reserved[2];
    BYTE data[capacity];
};
static_assert(sizeof(Packet)==capacity+32);
static Packet* bus;
static constexpr GUID queueKey={0x69e0dc4b,0xb420,0x424d,{0x9f,0x04,0x93,0xf4,0x91,0x32,0xe1,0x29}};
#define REQUIRE(x) do { if(FAILED(x))return false; }while(0)
static const char shader[]=R"(
ByteAddressBuffer pixels:register(t0);
cbuffer State:register(b0){uint width,height,left,top,opacity,space;};
float4 vs(uint v:SV_VertexID):SV_Position{
    return float4(v==1?3:-1,v==2?-3:1,0,1);
}
float3 pq(float3 c){
    float3 p=pow(saturate(c*0.0203),0.1593017578);
    return pow((0.8359375+18.8515625*p)/(1+18.6875*p),78.84375);
}
float4 ps(float4 pos:SV_Position):SV_Target{
    uint2 xy=uint2(pos.xy)-uint2(left,top);
    if(xy.x>=width || xy.y>=height) discard;
    uint t=pixels.Load(4*(xy.y*width+xy.x));
    float4 c=float4((t>>16)&255,(t>>8)&255,t&255,t>>24)/255.0;
    if(space!=0 && c.a>0){
        float3 linRGB=pow(saturate(c.rgb/c.a),2.2);
        c.rgb=(space==1?pq(linRGB):linRGB*2.0)*c.a;
    }
    return c*(opacity/255.0);
})";
struct Flight {
    ComPtr<ID3D12CommandAllocator> allocator;
    ComPtr<ID3D12Resource> upload;
    ComPtr<ID3D12GraphicsCommandList> list;
    UINT64 fenceValue=0;
};
struct Renderer {
    ComPtr<ID3D12CommandQueue> queue;
    ComPtr<ID3D12Device> device;
    ComPtr<ID3D12RootSignature> signature;
    ComPtr<ID3D12PipelineState> pso;
    ComPtr<ID3D12DescriptorHeap> views;
    ComPtr<ID3D12Fence> fence;
    DXGI_FORMAT format=DXGI_FORMAT_UNKNOWN;
    UINT64 submitted=0;
    Flight frames[4];
    bool init(ID3D12CommandQueue* q,DXGI_FORMAT fmt){
        queue=q;format=fmt;
        REQUIRE(q->GetDevice(IID_PPV_ARGS(&device)));
        REQUIRE(device->CreateFence(0,D3D12_FENCE_FLAG_NONE,IID_PPV_ARGS(&fence)));
        D3D12_DESCRIPTOR_HEAP_DESC hd={D3D12_DESCRIPTOR_HEAP_TYPE_RTV,4};
        REQUIRE(device->CreateDescriptorHeap(&hd,IID_PPV_ARGS(&views)));
        D3D12_ROOT_PARAMETER params[2]={};
        params[0].ParameterType=D3D12_ROOT_PARAMETER_TYPE_SRV;
        params[1].ParameterType=D3D12_ROOT_PARAMETER_TYPE_32BIT_CONSTANTS;
        params[1].Constants.Num32BitValues=6;
        D3D12_ROOT_SIGNATURE_DESC rd={2,params};
        ComPtr<ID3DBlob> sig,vs,ps;
        REQUIRE(D3D12SerializeRootSignature(&rd,D3D_ROOT_SIGNATURE_VERSION_1,&sig,nullptr));
        REQUIRE(device->CreateRootSignature(0,sig->GetBufferPointer(),sig->GetBufferSize(),IID_PPV_ARGS(&signature)));
        REQUIRE(D3DCompile(shader,sizeof(shader)-1,nullptr,nullptr,nullptr,"vs","vs_5_0",0,0,&vs,nullptr));
        REQUIRE(D3DCompile(shader,sizeof(shader)-1,nullptr,nullptr,nullptr,"ps","ps_5_0",0,0,&ps,nullptr));
        D3D12_GRAPHICS_PIPELINE_STATE_DESC p={};
        p.pRootSignature=signature.Get();
        p.VS={vs->GetBufferPointer(),vs->GetBufferSize()};
        p.PS={ps->GetBufferPointer(),ps->GetBufferSize()};
        p.RasterizerState.FillMode=D3D12_FILL_MODE_SOLID;
        p.RasterizerState.CullMode=D3D12_CULL_MODE_NONE;
        p.RasterizerState.DepthClipEnable=TRUE;
        p.SampleMask=UINT_MAX;p.SampleDesc.Count=1;
        p.PrimitiveTopologyType=D3D12_PRIMITIVE_TOPOLOGY_TYPE_TRIANGLE;
        p.NumRenderTargets=1;p.RTVFormats[0]=fmt;
        auto& blend=p.BlendState.RenderTarget[0];
        blend.BlendEnable=TRUE;
        blend.SrcBlend=blend.SrcBlendAlpha=D3D12_BLEND_ONE;
        blend.DestBlend=blend.DestBlendAlpha=D3D12_BLEND_INV_SRC_ALPHA;
        blend.BlendOp=blend.BlendOpAlpha=D3D12_BLEND_OP_ADD;
        blend.RenderTargetWriteMask=7;
        REQUIRE(device->CreateGraphicsPipelineState(&p,IID_PPV_ARGS(&pso)));
        D3D12_HEAP_PROPERTIES hp={D3D12_HEAP_TYPE_UPLOAD};
        D3D12_RESOURCE_DESC desc={};
        desc.Dimension=D3D12_RESOURCE_DIMENSION_BUFFER;
        desc.Width=capacity;desc.Height=desc.DepthOrArraySize=desc.MipLevels=1;
        desc.SampleDesc.Count=1;desc.Layout=D3D12_TEXTURE_LAYOUT_ROW_MAJOR;
        for(auto& f:frames){
            REQUIRE(device->CreateCommandAllocator(D3D12_COMMAND_LIST_TYPE_DIRECT,IID_PPV_ARGS(&f.allocator)));
            REQUIRE(device->CreateCommandList(0,D3D12_COMMAND_LIST_TYPE_DIRECT,f.allocator.Get(),pso.Get(),IID_PPV_ARGS(&f.list)));
            REQUIRE(f.list->Close());
            REQUIRE(device->CreateCommittedResource(&hp,D3D12_HEAP_FLAG_NONE,&desc,D3D12_RESOURCE_STATE_GENERIC_READ,nullptr,IID_PPV_ARGS(&f.upload)));
        }
        return true;
    }
    bool draw(ID3D12Resource* target){
        LONG epoch=bus->serial;
        MemoryBarrier();
        UINT w=bus->w,h=bus->h,opacity=bus->opacity;
        auto desc=target->GetDesc();
        if((epoch&1)||!opacity||opacity>255||!w||!h||w>330||h>110||desc.Width<w||desc.Height<h*2)return false;
        UINT slot=UINT(submitted%4);
        auto& f=frames[slot];
        if(fence->GetCompletedValue()<f.fenceValue)return false;
        void* data=nullptr;
        D3D12_RANGE none={0,0};
        REQUIRE(f.upload->Map(0,&none,&data));
        memcpy(data,bus->data,w*h*4);
        f.upload->Unmap(0,nullptr);
        MemoryBarrier();
        if(epoch!=bus->serial)return false;
        REQUIRE(f.allocator->Reset());
        auto l=f.list.Get();
        REQUIRE(l->Reset(f.allocator.Get(),pso.Get()));
        auto rtv=views->GetCPUDescriptorHandleForHeapStart();
        rtv.ptr+=slot*device->GetDescriptorHandleIncrementSize(D3D12_DESCRIPTOR_HEAP_TYPE_RTV);
        device->CreateRenderTargetView(target,nullptr,rtv);
        D3D12_RESOURCE_BARRIER barrier={};
        barrier.Transition={target,D3D12_RESOURCE_BARRIER_ALL_SUBRESOURCES,D3D12_RESOURCE_STATE_PRESENT,D3D12_RESOURCE_STATE_RENDER_TARGET};
        l->ResourceBarrier(1,&barrier);
        l->OMSetRenderTargets(1,&rtv,FALSE,nullptr);
        UINT x=UINT(desc.Width-w)/2,y=desc.Height/10;
        D3D12_VIEWPORT vp={float(x),float(y),float(w),float(h),0,1};
        D3D12_RECT rect={LONG(x),LONG(y),LONG(x+w),LONG(y+h)};
        l->RSSetViewports(1,&vp);l->RSSetScissorRects(1,&rect);
        l->SetGraphicsRootSignature(signature.Get());
        l->SetGraphicsRootShaderResourceView(0,f.upload->GetGPUVirtualAddress());
        UINT values[]={w,h,x,y,opacity,format==DXGI_FORMAT_R10G10B10A2_UNORM?1u:format==DXGI_FORMAT_R16G16B16A16_FLOAT?2u:0u};
        l->SetGraphicsRoot32BitConstants(1,6,values,0);
        l->IASetPrimitiveTopology(D3D_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
        l->DrawInstanced(3,1,0,0);
        barrier.Transition.StateBefore=D3D12_RESOURCE_STATE_RENDER_TARGET;
        barrier.Transition.StateAfter=D3D12_RESOURCE_STATE_PRESENT;
        l->ResourceBarrier(1,&barrier);
        REQUIRE(l->Close());
        ID3D12CommandList* lists[]={l};
        queue->ExecuteCommandLists(1,lists);
        f.fenceValue=++submitted;
        REQUIRE(queue->Signal(fence.Get(),submitted));
        return true;
    }
};

// Retain only our uploads and pipeline, never a reference to a swap-chain buffer.
static Renderer* renderer;
static SRWLOCK drawLock=SRWLOCK_INIT;
static bool drawFrame(IDXGISwapChain* swap){
    if(!bus || !bus->opacity || GetTickCount()-bus->tick>500)return false;
    ComPtr<ID3D12CommandQueue> queue;
    UINT bytes=sizeof(void*);
    REQUIRE(swap->GetPrivateData(queueKey,&bytes,queue.GetAddressOf()));
    if(!queue)return false;
    ComPtr<IDXGISwapChain3> chain;
    REQUIRE(swap->QueryInterface(IID_PPV_ARGS(&chain)));
    ComPtr<ID3D12Resource> target;
    REQUIRE(chain->GetBuffer(chain->GetCurrentBackBufferIndex(),IID_PPV_ARGS(&target)));
    auto fmt=target->GetDesc().Format;
    if(renderer && (renderer->queue.Get()!=queue.Get() || renderer->format!=fmt)){
        if(renderer->fence->GetCompletedValue()<renderer->submitted)return false;
        delete renderer;renderer=nullptr;
    }
    if(!renderer){
        static ULONGLONG retry;
        if(GetTickCount64()<retry)return false;
        auto r=new(std::nothrow) Renderer;
        if(!r || !r->init(queue.Get(),fmt)){delete r;retry=GetTickCount64()+5000;return false;}
        renderer=r;
    }
    return renderer->draw(target.Get());
}
static void overlay(IDXGISwapChain* swap,UINT flags){
    if((flags&DXGI_PRESENT_TEST)||!TryAcquireSRWLockExclusive(&drawLock))return;
    if(drawFrame(swap))bus->ack=GetTickCount();
    ReleaseSRWLockExclusive(&drawLock);
}

// DXGI's public COM methods. Keep the command queue passed by the application
// when creating each chain, so multiple queues never submit to the wrong one.
struct Method {void** table;UINT index;void* original;};
static Method hooks[32];
static int used;
static SRWLOCK methodLock=SRWLOCK_INIT;
static void attach(void* obj,UINT index,void* callback){
    auto table=*static_cast<void***>(obj);
    AcquireSRWLockExclusive(&methodLock);
    bool known=false;
    for(int i=0;i<used;i++)if(hooks[i].table==table && hooks[i].index==index)known=true;
    DWORD prior;
    if(!known && used<32 && table[index]!=callback && VirtualProtect(table+index,sizeof(void*),PAGE_READWRITE,&prior)){
        hooks[used++]={table,index,InterlockedExchangePointer(table+index,callback)};
        DWORD ignored;
        VirtualProtect(table+index,sizeof(void*),prior,&ignored);
    }
    ReleaseSRWLockExclusive(&methodLock);
}
template<typename F> static F original(void* obj,UINT index){
    auto table=*static_cast<void***>(obj);
    void* fn=nullptr;
    AcquireSRWLockShared(&methodLock);
    for(int i=0;i<used;i++)if(hooks[i].table==table && hooks[i].index==index)fn=hooks[i].original;
    ReleaseSRWLockShared(&methodLock);
    return reinterpret_cast<F>(fn);
}
static thread_local bool inside=false;
static HRESULT STDMETHODCALLTYPE present(IDXGISwapChain* s,UINT sync,UINT flags){
    auto next=original<decltype(&present)>(s,8);
    if(!next)return E_UNEXPECTED;
    if(inside)return next(s,sync,flags);
    inside=true;overlay(s,flags);
    auto result=next(s,sync,flags);inside=false;return result;
}
static HRESULT STDMETHODCALLTYPE present1(IDXGISwapChain1* s,UINT sync,UINT flags,const DXGI_PRESENT_PARAMETERS* params){
    auto next=original<decltype(&present1)>(s,22);
    if(!next)return E_UNEXPECTED;
    if(inside)return next(s,sync,flags,params);
    inside=true;overlay(s,flags);
    auto result=next(s,sync,flags,params);inside=false;return result;
}
static void follow(IUnknown* supplied,IDXGISwapChain* s){
    ComPtr<ID3D12CommandQueue> q;
    if(!s||!supplied||FAILED(supplied->QueryInterface(IID_PPV_ARGS(&q))) ||
        q->GetDesc().Type!=D3D12_COMMAND_LIST_TYPE_DIRECT)return;
    if(FAILED(s->SetPrivateDataInterface(queueKey,q.Get())))return;
    attach(s,8,(void*)present);
    ComPtr<IDXGISwapChain1> one;
    if(SUCCEEDED(s->QueryInterface(IID_PPV_ARGS(&one)))){
        attach(one.Get(),8,(void*)present);
        attach(one.Get(),22,(void*)present1);
    }
}
static HRESULT STDMETHODCALLTYPE create(IDXGIFactory* f,IUnknown* dev,DXGI_SWAP_CHAIN_DESC* desc,IDXGISwapChain** chain){
    auto next=original<decltype(&create)>(f,10);
    if(!next)return E_UNEXPECTED;
    auto hr=next(f,dev,desc,chain);
    if(SUCCEEDED(hr)&&chain)follow(dev,*chain);
    return hr;
}
static HRESULT STDMETHODCALLTYPE createWindow(IDXGIFactory2* f,IUnknown* dev,HWND hwnd,const DXGI_SWAP_CHAIN_DESC1* desc,
    const DXGI_SWAP_CHAIN_FULLSCREEN_DESC* full,IDXGIOutput* out,IDXGISwapChain1** chain){
    auto next=original<decltype(&createWindow)>(f,15);
    if(!next)return E_UNEXPECTED;
    auto hr=next(f,dev,hwnd,desc,full,out,chain);
    if(SUCCEEDED(hr)&&chain)follow(dev,*chain);
    return hr;
}
static void observe(IDXGIFactory* f){
    attach(f,10,(void*)create);
    ComPtr<IDXGIFactory2> f2;
    if(SUCCEEDED(f->QueryInterface(IID_PPV_ARGS(&f2)))){
        attach(f2.Get(),10,(void*)create);
        attach(f2.Get(),15,(void*)createWindow);
    }
}
static DWORD WINAPI initialize(void*){
    wchar_t name[96];
    swprintf_s(name,L"Local\\GreatBattle.WaveDX.%lu",GetCurrentProcessId());
    HANDLE mapping=CreateFileMappingW(INVALID_HANDLE_VALUE,nullptr,PAGE_READWRITE,0,sizeof(Packet),name);
    if(!mapping)return 1;
    bus=(Packet*)MapViewOfFile(mapping,FILE_MAP_ALL_ACCESS,0,0,sizeof(Packet));
    // Keep the named section alive until the separate counter process opens it.
    if(!bus){CloseHandle(mapping);return 1;}
    ComPtr<IDXGIFactory2> factory;
    if(FAILED(CreateDXGIFactory2(0,IID_PPV_ARGS(&factory))))return 2;
    observe(factory.Get());
    ComPtr<IDXGIFactory1> f1;
    if(SUCCEEDED(CreateDXGIFactory1(IID_PPV_ARGS(&f1))))observe(f1.Get());
    return 0;
}
#ifndef HUD_TEST
BOOL WINAPI DllMain(HINSTANCE dll,DWORD reason,LPVOID){
    if(reason==DLL_PROCESS_ATTACH){
        // Callbacks live until process teardown. Leave DXGI initialization outside the loader lock.
        HANDLE worker=CreateThread(nullptr,0,[](LPVOID p)->DWORD{
            HMODULE self;
            if(!GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS|GET_MODULE_HANDLE_EX_FLAG_PIN,(LPCWSTR)p,&self))return 1;
            return initialize(nullptr);
        },dll,0,nullptr);
        if(worker)CloseHandle(worker);
    }
    return TRUE;
}
#endif
