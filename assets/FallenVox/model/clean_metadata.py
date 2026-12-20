"""Remove render provenance from the ancillary data of distributed PNG files.
The compressed image payload and colour profile are kept byte-for-byte.
"""
from pathlib import Path
import struct,zlib
def clean_metadata(src,dest):
 data=Path(src).read_bytes()
 assert data[:8]==b'\x89PNG\r\n\x1a\n'
 out=bytearray(data[:8]);i=8
 while i<len(data):
  size,tag=struct.unpack_from('>I4s',data,i)
  end=i+size+12
  assert end<=len(data) and zlib.crc32(data[i+4:end-4])==int.from_bytes(data[end-4:end],'big')
  if tag not in (b'eXIf',b'iTXt',b'tEXt',b'zTXt',b'tIME'):
   out.extend(data[i:end])
  i=end
 assert tag==b'IEND'
 Path(dest).write_bytes(out)
