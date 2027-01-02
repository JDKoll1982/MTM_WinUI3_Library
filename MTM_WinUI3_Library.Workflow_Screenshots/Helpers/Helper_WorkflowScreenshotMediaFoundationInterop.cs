using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace MTM_WinUI3_Library.Workflow_Screenshots.Helpers;

/// <summary>
/// Media Foundation COM interfaces in their documented vtable order. Every call is a
/// <see cref="PreserveSigAttribute"/> int so the caller checks the HRESULT itself.
/// </summary>
[GeneratedComInterface]
[Guid("2cd2d921-c447-44a7-a13c-4adabfc247e3")]
internal partial interface IMFAttributes
{
    [PreserveSig] int GetItem(Guid guidKey, nint pValue);
    [PreserveSig] int GetItemType(Guid guidKey, out int pType);
    [PreserveSig] int CompareItem(Guid guidKey, nint value, out int pbResult);
    [PreserveSig] int Compare(IMFAttributes pTheirs, int matchType, out int pbResult);
    [PreserveSig] int GetUINT32(Guid guidKey, out uint punValue);
    [PreserveSig] int GetUINT64(Guid guidKey, out ulong punValue);
    [PreserveSig] int GetDouble(Guid guidKey, out double pfValue);
    [PreserveSig] int GetGUID(Guid guidKey, out Guid pguidValue);
    [PreserveSig] int GetStringLength(Guid guidKey, out uint pcchLength);
    [PreserveSig] int GetString(Guid guidKey, nint pwszValue, uint cchBufSize, nint pcchLength);
    [PreserveSig] int GetAllocatedString(Guid guidKey, nint ppwszValue, nint pcchLength);
    [PreserveSig] int GetBlobSize(Guid guidKey, out uint pcbBlobSize);
    [PreserveSig] int GetBlob(Guid guidKey, nint pBuf, uint cbBufSize, nint pcbBlobSize);
    [PreserveSig] int GetAllocatedBlob(Guid guidKey, nint ppBuf, nint pcbSize);
    [PreserveSig] int GetUnknown(Guid guidKey, in Guid riid, nint ppv);
    [PreserveSig] int SetItem(Guid guidKey, nint value);
    [PreserveSig] int DeleteItem(Guid guidKey);
    [PreserveSig] int DeleteAllItems();
    [PreserveSig] int SetUINT32(Guid guidKey, uint unValue);
    [PreserveSig] int SetUINT64(Guid guidKey, ulong unValue);
    [PreserveSig] int SetDouble(Guid guidKey, double fValue);
    [PreserveSig] int SetGUID(Guid guidKey, in Guid guidValue);
    [PreserveSig] int SetString(Guid guidKey, nint wszValue);
    [PreserveSig] int SetBlob(Guid guidKey, nint pBuf, uint cbBufSize);
    [PreserveSig] int SetUnknown(Guid guidKey, nint pUnknown);
    [PreserveSig] int LockStore();
    [PreserveSig] int UnlockStore();
    [PreserveSig] int GetCount(out uint pcItems);
    [PreserveSig] int GetItemByIndex(uint unIndex, out Guid pguidKey, nint pValue);
    [PreserveSig] int CopyAllItems(IMFAttributes pDest);
}

[GeneratedComInterface]
[Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555")]
internal partial interface IMFMediaType : IMFAttributes
{
    [PreserveSig] int GetMajorType(out Guid pguidMajorType);
    [PreserveSig] int IsCompressedFormat(out int pfCompressed);
    [PreserveSig] int IsEqual(IMFMediaType pIMediaType, out uint pdwFlags);
    [PreserveSig] int GetRepresentation(Guid guidRepresentation, out nint ppvRepresentation);
    [PreserveSig] int FreeRepresentation(Guid guidRepresentation, nint pvRepresentation);
}

[GeneratedComInterface]
[Guid("3137f1cd-fe5e-4805-a5d8-fb477448cb3d")]
internal partial interface IMFSinkWriter
{
    [PreserveSig] int AddStream(IMFAttributes pTargetMediaType, out uint pdwStreamIndex);
    [PreserveSig] int SetInputMediaType(uint dwStreamIndex, IMFMediaType pInputMediaType, IMFAttributes? pEncodingParameters);
    [PreserveSig] int BeginWriting();
    [PreserveSig] int WriteSample(uint dwStreamIndex, IMFSample pSample);
    [PreserveSig] int SendStreamTick(uint dwStreamIndex, long llTimestamp);
    [PreserveSig] int PlaceMarker(uint dwStreamIndex, nint pvContext);
    [PreserveSig] int NotifyEndOfSegment(uint dwStreamIndex);
    [PreserveSig] int Flush(uint dwStreamIndex);
    [PreserveSig] int Finalize();
    [PreserveSig] int GetServiceForStream(uint dwStreamIndex, in Guid guidService, in Guid riid, out nint ppvObject);
    [PreserveSig] int GetStatistics(uint dwStreamIndex, out nint pStats);
}

[GeneratedComInterface]
[Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4")]
internal partial interface IMFSample : IMFAttributes
{
    [PreserveSig] int GetSampleFlags(out uint pdwSampleFlags);
    [PreserveSig] int SetSampleFlags(uint dwSampleFlags);
    [PreserveSig] int GetSampleTime(out long phnsSampleTime);
    [PreserveSig] int SetSampleTime(long hnsSampleTime);
    [PreserveSig] int GetSampleDuration(out long phnsSampleDuration);
    [PreserveSig] int SetSampleDuration(long hnsSampleDuration);
    [PreserveSig] int GetBufferCount(out uint pdwBufferCount);
    [PreserveSig] int GetBufferByIndex(uint dwIndex, out nint ppBuffer);
    [PreserveSig] int ConvertToContiguousBuffer(out nint ppBuffer);
    [PreserveSig] int AddBuffer(IMFMediaBuffer pBuffer);
    [PreserveSig] int RemoveBufferByIndex(uint dwIndex);
    [PreserveSig] int RemoveAllBuffers();
    [PreserveSig] int GetTotalLength(out uint pcbTotalLength);
    [PreserveSig] int CopyToBuffer(IMFMediaBuffer pBuffer);
}

[GeneratedComInterface]
[Guid("045fa593-8799-42b8-bc8d-8968c6453507")]
internal partial interface IMFMediaBuffer
{
    [PreserveSig] int Lock(out nint ppbBuffer, out uint pcbMaxLength, out uint pcbCurrentLength);
    [PreserveSig] int Unlock();
    [PreserveSig] int GetCurrentLength(out uint pcbCurrentLength);
    [PreserveSig] int SetCurrentLength(uint cbCurrentLength);
    [PreserveSig] int GetMaxLength(out uint pcbMaxLength);
}
