"""Native Windows Media Foundation audio decoder (zero external dependencies).

Decodes MP3, M4A, AAC, WMA, FLAC, WAV, etc. directly to float32 PCM arrays
using built-in Windows `mfplat.dll` and `mfreadwrite.dll` via ctypes COM vtables.
"""
import sys
import ctypes
from ctypes import POINTER, Structure, byref, c_int32, c_int64, c_uint32, c_uint64, c_void_p, c_wchar_p
import os
from pathlib import Path
import threading
import uuid

_MF_LOCK = threading.Lock()
_MF_VERSION = 0x00020070
_MF_SOURCE_READER_FIRST_AUDIO_STREAM = 0xFFFFFFFD
_MF_SOURCE_READER_ALL_STREAMS = 0xFFFFFFFE
_MF_SOURCE_READERF_ENDOFSTREAM = 0x00000002


class GUID(Structure):
    _fields_ = [
        ("Data1", c_uint32),
        ("Data2", ctypes.c_uint16),
        ("Data3", ctypes.c_uint16),
        ("Data4", ctypes.c_ubyte * 8),
    ]

    @classmethod
    def from_str(cls, s):
        u = uuid.UUID(s)
        g = cls()
        g.Data1 = u.time_low
        g.Data2 = u.time_mid
        g.Data3 = u.time_hi_version
        for i, b in enumerate(u.bytes[8:]):
            g.Data4[i] = b
        return g


_MF_MT_MAJOR_TYPE = GUID.from_str("48eba18e-f8c9-4687-bf11-0a74c9f96a8f")
_MF_MT_SUBTYPE = GUID.from_str("f7e34c9a-42e8-4714-b74b-cb29d72c35e5")
_MF_MT_AUDIO_NUM_CHANNELS = GUID.from_str("37e48bf5-645e-4c5b-89de-ada9e29b696a")
_MF_MT_AUDIO_SAMPLES_PER_SECOND = GUID.from_str("5faeeae7-0290-4c31-9e8a-c534f68d9dba")
_MF_MT_AUDIO_BITS_PER_SAMPLE = GUID.from_str("f2deb57f-40fa-4764-aa33-ed4f2d1ff669")
_MFMediaType_Audio = GUID.from_str("73647561-0000-0010-8000-00aa00389b71")
_MFAudioFormat_PCM = GUID.from_str("00000001-0000-0010-8000-00aa00389b71")


def _vcall(ptr, index, restype, *argtypes):
    vtbl = ctypes.cast(ptr, POINTER(POINTER(c_void_p))).contents
    fn_type = ctypes.WINFUNCTYPE(restype, c_void_p, *argtypes)
    return fn_type(vtbl[index])


def _release(ptr):
    if ptr and ptr.value:
        try:
            _vcall(ptr, 2, c_uint32)(ptr)
        except Exception:
            pass


def decode_audio_mf(path, max_seconds=1800):
    """Decode any Windows-supported audio file to (float32_array[N, ch], sample_rate, channels)."""
    if sys.platform != "win32":
        raise RuntimeError("Windows Media Foundation is only available on Windows")
    import numpy as np

    fpath = str(Path(path).resolve())
    ole32 = ctypes.windll.ole32
    mfplat = ctypes.windll.mfplat
    mfreadwrite = ctypes.windll.mfreadwrite

    ole32.CoInitializeEx.argtypes = [c_void_p, c_uint32]
    ole32.CoInitializeEx.restype = c_int32
    mfplat.MFStartup.argtypes = [c_uint32, c_uint32]
    mfplat.MFStartup.restype = c_int32
    mfplat.MFShutdown.argtypes = []
    mfplat.MFShutdown.restype = c_int32
    mfplat.MFCreateMediaType.argtypes = [POINTER(c_void_p)]
    mfplat.MFCreateMediaType.restype = c_int32
    mfreadwrite.MFCreateSourceReaderFromURL.argtypes = [c_wchar_p, c_void_p, POINTER(c_void_p)]
    mfreadwrite.MFCreateSourceReaderFromURL.restype = c_int32

    with _MF_LOCK:
        co_hr = ole32.CoInitializeEx(None, 0)  # COINIT_MULTITHREADED
        mf_hr = mfplat.MFStartup(_MF_VERSION, 0)
        if mf_hr < 0:
            if co_hr in (0, 1):
                ole32.CoUninitialize()
            raise RuntimeError(f"MFStartup failed: 0x{mf_hr & 0xFFFFFFFF:08X}")

        reader = c_void_p()
        req_type = c_void_p()
        actual_type = c_void_p()
        try:
            hr = mfreadwrite.MFCreateSourceReaderFromURL(fpath, None, byref(reader))
            if hr < 0:
                raise ValueError(f"无法打开音频文件 (0x{hr & 0xFFFFFFFF:08X})")

            # Select only first audio stream
            _vcall(reader, 4, c_int32, c_uint32, c_int32)(reader, _MF_SOURCE_READER_ALL_STREAMS, 0)
            hr = _vcall(reader, 4, c_int32, c_uint32, c_int32)(reader, _MF_SOURCE_READER_FIRST_AUDIO_STREAM, 1)
            if hr < 0:
                raise ValueError("文件中未找到音频流")

            # Request uncompressed 16-bit PCM output
            hr = mfplat.MFCreateMediaType(byref(req_type))
            if hr < 0:
                raise RuntimeError("MFCreateMediaType failed")
            _vcall(req_type, 24, c_int32, POINTER(GUID), POINTER(GUID))(req_type, byref(_MF_MT_MAJOR_TYPE), byref(_MFMediaType_Audio))
            _vcall(req_type, 24, c_int32, POINTER(GUID), POINTER(GUID))(req_type, byref(_MF_MT_SUBTYPE), byref(_MFAudioFormat_PCM))
            _vcall(req_type, 21, c_int32, POINTER(GUID), c_uint32)(req_type, byref(_MF_MT_AUDIO_BITS_PER_SAMPLE), 16)

            hr = _vcall(reader, 7, c_int32, c_uint32, POINTER(c_uint32), c_void_p)(
                reader, _MF_SOURCE_READER_FIRST_AUDIO_STREAM, None, req_type
            )
            if hr < 0:
                raise ValueError("不支持该音频编码格式")

            hr = _vcall(reader, 6, c_int32, c_uint32, POINTER(c_void_p))(
                reader, _MF_SOURCE_READER_FIRST_AUDIO_STREAM, byref(actual_type)
            )
            if hr < 0:
                raise RuntimeError("GetCurrentMediaType failed")

            ch = c_uint32(2)
            sr = c_uint32(44100)
            bits = c_uint32(16)
            _vcall(actual_type, 7, c_int32, POINTER(GUID), POINTER(c_uint32))(actual_type, byref(_MF_MT_AUDIO_NUM_CHANNELS), byref(ch))
            _vcall(actual_type, 7, c_int32, POINTER(GUID), POINTER(c_uint32))(actual_type, byref(_MF_MT_AUDIO_SAMPLES_PER_SECOND), byref(sr))
            _vcall(actual_type, 7, c_int32, POINTER(GUID), POINTER(c_uint32))(actual_type, byref(_MF_MT_AUDIO_BITS_PER_SAMPLE), byref(bits))

            channels = max(1, int(ch.value))
            sample_rate = max(8000, int(sr.value))
            bytes_per_sample = max(2, int(bits.value) // 8)
            max_bytes = int(max_seconds * sample_rate * channels * bytes_per_sample)

            read_sample = _vcall(
                reader, 9, c_int32,
                c_uint32, c_uint32, POINTER(c_uint32), POINTER(c_uint32), POINTER(c_int64), POINTER(c_void_p)
            )

            chunks = []
            total_bytes = 0
            stream_idx = c_uint32()
            flags = c_uint32()
            timestamp = c_int64()
            while total_bytes < max_bytes:
                sample = c_void_p()
                hr = read_sample(reader, _MF_SOURCE_READER_FIRST_AUDIO_STREAM, 0, byref(stream_idx), byref(flags), byref(timestamp), byref(sample))
                if hr < 0:
                    raise RuntimeError(f"ReadSample failed: 0x{hr & 0xFFFFFFFF:08X}")
                if sample.value:
                    buf = c_void_p()
                    try:
                        hr2 = _vcall(sample, 41, c_int32, POINTER(c_void_p))(sample, byref(buf))
                        if hr2 >= 0 and buf.value:
                            data_ptr = c_void_p()
                            max_len = c_uint32()
                            cur_len = c_uint32()
                            hr3 = _vcall(buf, 3, c_int32, POINTER(c_void_p), POINTER(c_uint32), POINTER(c_uint32))(
                                buf, byref(data_ptr), byref(max_len), byref(cur_len)
                            )
                            if hr3 >= 0 and cur_len.value > 0:
                                raw = ctypes.string_at(data_ptr.value, cur_len.value)
                                chunks.append(raw)
                                total_bytes += cur_len.value
                                _vcall(buf, 4, c_int32)(buf)
                    finally:
                        _release(buf)
                        _release(sample)
                if flags.value & _MF_SOURCE_READERF_ENDOFSTREAM:
                    break

            pcm = b"".join(chunks)
            if not pcm:
                return np.zeros((0, channels), dtype=np.float32), sample_rate, channels
            if bytes_per_sample == 4:
                arr = np.frombuffer(pcm, dtype=np.float32)
            else:
                arr = np.frombuffer(pcm[: (len(pcm) // (2 * channels)) * 2 * channels], dtype=np.int16).astype(np.float32) / 32768.0
            arr = arr.reshape(-1, channels)
            return arr, sample_rate, channels
        finally:
            _release(actual_type)
            _release(req_type)
            _release(reader)
            mfplat.MFShutdown()
            if co_hr in (0, 1):
                ole32.CoUninitialize()
