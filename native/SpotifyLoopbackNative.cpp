// Native WASAPI process-specific loopback helper for Spotify Radio Mod.
// Made by fard4dilek
// Uses WRL's FtmBase to implement an agile IActivateAudioInterfaceCompletionHandler,
// which the Windows audio activation API requires (managed CCWs cannot aggregate FTM).
// This is a read-only tap: the target application keeps playing to its normal output.
//
// Build (x64 Developer Command Prompt):
//   rc SpotifyLoopbackNative.rc
//   cl /nologo /O2 /EHsc /LD SpotifyLoopbackNative.cpp SpotifyLoopbackNative.res /link Mmdevapi.lib Ole32.lib Advapi32.lib

#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <mmdeviceapi.h>
#include <audioclient.h>
#include <audiopolicy.h>
#include <audioclientactivationparams.h>
#include <wrl/client.h>
#include <wrl/implements.h>

#include <atomic>
#include <mutex>
#include <thread>
#include <unordered_map>
#include <vector>

using Microsoft::WRL::ComPtr;
using Microsoft::WRL::FtmBase;
using Microsoft::WRL::Make;
using Microsoft::WRL::RuntimeClass;
using Microsoft::WRL::RuntimeClassFlags;
using Microsoft::WRL::RuntimeClassType;

namespace
{
    constexpr wchar_t kVirtualDevice[] = L"VAD\\Process_Loopback";
    constexpr int kRingCapacity = 1 << 18; // 262144 mono float samples
    constexpr int kRingMask = kRingCapacity - 1;
    constexpr int kChannels = 2;
    constexpr int kBits = 16;

    struct CaptureState
    {
        std::mutex mutex;
        ComPtr<IAudioClient> audioClient;
        ComPtr<IAudioCaptureClient> captureClient;
        HANDLE eventHandle = nullptr;
        std::thread thread;
        std::atomic<bool> stop{ false };
        std::atomic<bool> running{ false };
        DWORD targetPid = 0;

        float ring[kRingCapacity]{};
        std::atomic<int> writeIndex{ 0 };
        std::atomic<int> readIndex{ 0 };
    };

    CaptureState g_state;

    class ActivationHandler : public RuntimeClass<RuntimeClassFlags<RuntimeClassType::ClassicCom>, FtmBase, IActivateAudioInterfaceCompletionHandler>
    {
    public:
        ActivationHandler() : doneEvent_(CreateEvent(nullptr, FALSE, FALSE, nullptr)) {}

        ~ActivationHandler() override
        {
            if (doneEvent_ != nullptr) CloseHandle(doneEvent_);
        }

        HRESULT Wait(DWORD milliseconds)
        {
            if (doneEvent_ == nullptr) return E_OUTOFMEMORY;
            DWORD wait = WaitForSingleObject(doneEvent_, milliseconds);
            return wait == WAIT_OBJECT_0 ? S_OK : (wait == WAIT_TIMEOUT ? HRESULT_FROM_WIN32(ERROR_TIMEOUT) : HRESULT_FROM_WIN32(GetLastError()));
        }

        HRESULT Result() const { return result_; }
        IUnknown* ActivatedInterface() const { return activated_.Get(); }

        STDMETHOD(ActivateCompleted)(IActivateAudioInterfaceAsyncOperation* operation) override
        {
            HRESULT hr = E_UNEXPECTED;
            if (operation != nullptr)
            {
                HRESULT activateResult = E_UNEXPECTED;
                ComPtr<IUnknown> punk;
                hr = operation->GetActivateResult(&activateResult, &punk);
                if (SUCCEEDED(hr))
                {
                    result_ = activateResult;
                    if (SUCCEEDED(activateResult))
                    {
                        activated_ = std::move(punk);
                    }
                }
                else
                {
                    result_ = hr;
                }
            }
            if (doneEvent_ != nullptr) SetEvent(doneEvent_);
            return S_OK;
        }

    private:
        HANDLE doneEvent_ = nullptr;
        HRESULT result_ = E_FAIL;
        ComPtr<IUnknown> activated_;
    };

    void PushSilence(int frames)
    {
        int w = g_state.writeIndex.load(std::memory_order_relaxed);
        int r = g_state.readIndex.load(std::memory_order_relaxed);
        unsigned used = static_cast<unsigned>(w - r);
        int freeSlots = kRingCapacity - 1 - static_cast<int>(used < kRingCapacity ? used : kRingCapacity);
        int toWrite = frames < freeSlots ? frames : freeSlots;
        for (int i = 0; i < toWrite; ++i)
        {
            g_state.ring[(w + i) & kRingMask] = 0.0f;
        }
        if (toWrite > 0)
        {
            g_state.writeIndex.store(w + toWrite, std::memory_order_release);
        }
    }

    void DrainPackets()
    {
        IAudioCaptureClient* capture = g_state.captureClient.Get();
        if (capture == nullptr) return;

        std::vector<short> pcm;
        while (!g_state.stop.load(std::memory_order_relaxed))
        {
            UINT32 nextPacket = 0;
            if (FAILED(capture->GetNextPacketSize(&nextPacket)) || nextPacket == 0) return;

            BYTE* data = nullptr;
            UINT32 frames = 0;
            DWORD flags = 0;
            UINT64 devicePosition = 0;
            UINT64 qpcPosition = 0;
            HRESULT hr = capture->GetBuffer(&data, &frames, &flags, &devicePosition, &qpcPosition);
            if (FAILED(hr) || frames == 0) return;

            if ((flags & AUDCLNT_BUFFERFLAGS_SILENT) != 0)
            {
                PushSilence(static_cast<int>(frames));
            }
            else if (data != nullptr)
            {
                size_t totalShorts = static_cast<size_t>(frames) * kChannels;
                if (pcm.size() < totalShorts) pcm.resize(totalShorts);
                std::memcpy(pcm.data(), data, totalShorts * sizeof(short));

                int w = g_state.writeIndex.load(std::memory_order_relaxed);
                int r = g_state.readIndex.load(std::memory_order_relaxed);
                unsigned used = static_cast<unsigned>(w - r);
                int freeSlots = kRingCapacity - 1 - static_cast<int>(used < kRingCapacity ? used : kRingCapacity);
                int toWrite = static_cast<int>(frames) < freeSlots ? static_cast<int>(frames) : freeSlots;

                for (int f = 0; f < toWrite; ++f)
                {
                    float left = pcm[f * kChannels] / 32768.0f;
                    float right = pcm[f * kChannels + 1] / 32768.0f;
                    g_state.ring[(w + f) & kRingMask] = (left + right) * 0.5f;
                }
                if (toWrite > 0)
                {
                    g_state.writeIndex.store(w + toWrite, std::memory_order_release);
                }
            }
            capture->ReleaseBuffer(frames);
        }
    }

    void CaptureLoop()
    {
        while (!g_state.stop.load(std::memory_order_relaxed))
        {
            DWORD wait = WaitForSingleObject(g_state.eventHandle, 100);
            if (wait == WAIT_FAILED || g_state.stop.load(std::memory_order_relaxed)) break;
            if (wait == WAIT_TIMEOUT) continue;
            DrainPackets();
        }
    }

    void StopLocked()
    {
        g_state.stop.store(true, std::memory_order_relaxed);
        if (g_state.eventHandle != nullptr) SetEvent(g_state.eventHandle);
        if (g_state.thread.joinable()) g_state.thread.join();
        if (g_state.audioClient)
        {
            g_state.audioClient->Stop();
            g_state.audioClient.Reset();
        }
        g_state.captureClient.Reset();
        g_state.audioClient.Reset();
        if (g_state.eventHandle != nullptr)
        {
            CloseHandle(g_state.eventHandle);
            g_state.eventHandle = nullptr;
        }
        g_state.running.store(false, std::memory_order_release);
        g_state.targetPid = 0;
        g_state.writeIndex.store(0, std::memory_order_relaxed);
        g_state.readIndex.store(0, std::memory_order_relaxed);
    }
}

    std::mutex g_volumeMutex;
    std::unordered_map<DWORD, float> g_originalVolumes;

    HRESULT FindSessionVolume(DWORD targetPid, ComPtr<ISimpleAudioVolume>* outVolume)
    {
        if (targetPid == 0 || outVolume == nullptr) return E_INVALIDARG;
        outVolume->Reset();

        HRESULT coInit = CoInitializeEx(nullptr, COINIT_MULTITHREADED);
        bool comInitialized = SUCCEEDED(coInit);
        if (FAILED(coInit) && coInit != RPC_E_CHANGED_MODE)
        {
            return coInit;
        }

        HRESULT hr = E_FAIL;
        do
        {
            ComPtr<IMMDeviceEnumerator> enumerator;
            hr = CoCreateInstance(__uuidof(MMDeviceEnumerator), nullptr, CLSCTX_ALL, IID_PPV_ARGS(&enumerator));
            if (FAILED(hr)) break;

            ComPtr<IMMDevice> device;
            hr = enumerator->GetDefaultAudioEndpoint(eRender, eConsole, &device);
            if (FAILED(hr)) break;

            ComPtr<IAudioSessionManager2> manager;
            hr = device->Activate(__uuidof(IAudioSessionManager2), CLSCTX_ALL, nullptr,
                reinterpret_cast<void**>(manager.GetAddressOf()));
            if (FAILED(hr)) break;

            ComPtr<IAudioSessionEnumerator> sessions;
            hr = manager->GetSessionEnumerator(&sessions);
            if (FAILED(hr)) break;

            int count = 0;
            hr = sessions->GetCount(&count);
            if (FAILED(hr)) break;

            hr = E_FAIL;
            for (int i = 0; i < count; ++i)
            {
                ComPtr<IAudioSessionControl> control;
                if (FAILED(sessions->GetSession(i, &control))) continue;
                ComPtr<IAudioSessionControl2> control2;
                if (FAILED(control.As(&control2))) continue;
                DWORD pid = 0;
                if (FAILED(control2->GetProcessId(&pid)) || pid != targetPid) continue;

                ComPtr<ISimpleAudioVolume> volume;
                hr = control2.As(&volume);
                if (SUCCEEDED(hr)) *outVolume = std::move(volume);
                break;
            }
        } while (false);

        if (comInitialized) CoUninitialize();
        return hr;
    }

extern "C"
{
    // Sets a process's Windows Volume Mixer level (0..1) while remembering its original level.
    // Unlike per-session mute, this never touches Windows' default output device.
    __declspec(dllexport) HRESULT SRL_SetProcessVolume(DWORD targetPid, float level)
    {
        if (level < 0.0f || level > 1.0f) return E_INVALIDARG;
        ComPtr<ISimpleAudioVolume> volume;
        HRESULT hr = FindSessionVolume(targetPid, &volume);
        if (FAILED(hr)) return hr;

        float clamped = level < 0.0f ? 0.0f : (level > 1.0f ? 1.0f : level);
        {
            std::lock_guard<std::mutex> lock(g_volumeMutex);
            if (g_originalVolumes.find(targetPid) == g_originalVolumes.end())
            {
                float original = 1.0f;
                if (FAILED(volume->GetMasterVolume(&original))) return E_FAIL;
                g_originalVolumes[targetPid] = original;
            }
        }
        return volume->SetMasterVolume(clamped, nullptr);
    }

    __declspec(dllexport) void SRL_RestoreProcessVolume(DWORD targetPid)
    {
        float original = 1.0f;
        bool found = false;
        {
            std::lock_guard<std::mutex> lock(g_volumeMutex);
            auto it = g_originalVolumes.find(targetPid);
            if (it != g_originalVolumes.end())
            {
                original = it->second;
                g_originalVolumes.erase(it);
                found = true;
            }
        }
        if (!found) return;

        ComPtr<ISimpleAudioVolume> volume;
        if (SUCCEEDED(FindSessionVolume(targetPid, &volume)))
        {
            volume->SetMasterVolume(original, nullptr);
        }
    }

    __declspec(dllexport) void SRL_RestoreAllVolumes()
    {
        std::unordered_map<DWORD, float> snapshot;
        {
            std::lock_guard<std::mutex> lock(g_volumeMutex);
            snapshot = g_originalVolumes;
            g_originalVolumes.clear();
        }
        for (const auto& entry : snapshot)
        {
            ComPtr<ISimpleAudioVolume> volume;
            if (SUCCEEDED(FindSessionVolume(entry.first, &volume)))
            {
                volume->SetMasterVolume(entry.second, nullptr);
            }
        }
    }

    __declspec(dllexport) HRESULT SRL_Start(DWORD targetPid, int sampleRate)
    {
        if (targetPid == 0 || sampleRate <= 0) return E_INVALIDARG;
        std::lock_guard<std::mutex> lock(g_state.mutex);
        StopLocked();
        g_state.stop.store(false, std::memory_order_relaxed);

        HRESULT hr = CoInitializeEx(nullptr, COINIT_MULTITHREADED);
        bool comInitialized = SUCCEEDED(hr) || hr == RPC_E_CHANGED_MODE;
        hr = S_OK;

        do
        {
            auto handler = Make<ActivationHandler>();
            if (!handler) { hr = E_OUTOFMEMORY; break; }

            AUDIOCLIENT_ACTIVATION_PARAMS params{};
            params.ActivationType = AUDIOCLIENT_ACTIVATION_TYPE_PROCESS_LOOPBACK;
            params.ProcessLoopbackParams.TargetProcessId = targetPid;
            params.ProcessLoopbackParams.ProcessLoopbackMode = PROCESS_LOOPBACK_MODE_INCLUDE_TARGET_PROCESS_TREE;

            PROPVARIANT pv{};
            pv.vt = VT_BLOB;
            pv.blob.cbSize = sizeof(params);
            pv.blob.pBlobData = reinterpret_cast<BYTE*>(&params);

            ComPtr<IActivateAudioInterfaceAsyncOperation> operation;
            hr = ActivateAudioInterfaceAsync(kVirtualDevice, __uuidof(IAudioClient), &pv, handler.Get(), &operation);
            if (FAILED(hr)) break;

            hr = handler->Wait(10000);
            if (FAILED(hr)) break;

            hr = handler->Result();
            if (FAILED(hr)) break;

            ComPtr<IAudioClient> client;
            hr = handler->ActivatedInterface()->QueryInterface(__uuidof(IAudioClient), reinterpret_cast<void**>(client.GetAddressOf()));
            if (FAILED(hr)) break;

            WAVEFORMATEX format{};
            format.wFormatTag = WAVE_FORMAT_PCM;
            format.nChannels = kChannels;
            format.nSamplesPerSec = static_cast<DWORD>(sampleRate);
            format.wBitsPerSample = kBits;
            format.nBlockAlign = kChannels * kBits / 8;
            format.nAvgBytesPerSec = format.nSamplesPerSec * format.nBlockAlign;

            DWORD flags = AUDCLNT_STREAMFLAGS_LOOPBACK | AUDCLNT_STREAMFLAGS_EVENTCALLBACK |
                          AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM | AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY;
            hr = client->Initialize(AUDCLNT_SHAREMODE_SHARED, flags, 0, 0, &format, nullptr);
            if (FAILED(hr)) break;

            HANDLE eventHandle = CreateEvent(nullptr, FALSE, FALSE, nullptr);
            if (eventHandle == nullptr) { hr = HRESULT_FROM_WIN32(GetLastError()); break; }

            hr = client->SetEventHandle(eventHandle);
            if (FAILED(hr)) { CloseHandle(eventHandle); break; }

            ComPtr<IAudioCaptureClient> captureClient;
            hr = client->GetService(__uuidof(IAudioCaptureClient), reinterpret_cast<void**>(captureClient.GetAddressOf()));
            if (FAILED(hr)) { CloseHandle(eventHandle); break; }

            hr = client->Start();
            if (FAILED(hr)) { CloseHandle(eventHandle); break; }

            g_state.audioClient = std::move(client);
            g_state.captureClient = std::move(captureClient);
            g_state.eventHandle = eventHandle;
            g_state.targetPid = targetPid;
            g_state.running.store(true, std::memory_order_release);
            g_state.thread = std::thread(CaptureLoop);
            return S_OK;
        } while (false);

        StopLocked();
        if (comInitialized) CoUninitialize();
        return hr;
    }

    __declspec(dllexport) void SRL_Stop()
    {
        std::lock_guard<std::mutex> lock(g_state.mutex);
        StopLocked();
    }

    __declspec(dllexport) int SRL_IsRunning()
    {
        return g_state.running.load(std::memory_order_acquire) ? 1 : 0;
    }

    __declspec(dllexport) DWORD SRL_TargetPid()
    {
        return g_state.targetPid;
    }

    __declspec(dllexport) int SRL_Read(float* destination, int count)
    {
        if (destination == nullptr || count <= 0 || !g_state.running.load(std::memory_order_acquire)) return 0;

        int w = g_state.writeIndex.load(std::memory_order_acquire);
        int r = g_state.readIndex.load(std::memory_order_relaxed);
        unsigned avail = static_cast<unsigned>(w - r);
        if (avail == 0) return 0;
        if (avail > kRingCapacity) avail = kRingCapacity;
        int n = count < static_cast<int>(avail) ? count : static_cast<int>(avail);
        for (int i = 0; i < n; ++i)
        {
            destination[i] = g_state.ring[(r + i) & kRingMask];
        }
        g_state.readIndex.store(r + n, std::memory_order_release);
        return n;
    }
}
