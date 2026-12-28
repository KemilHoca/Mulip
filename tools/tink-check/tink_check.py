"""Mulip'in şifreli akışını Google Tink ile karşılaştırır (yalnız geliştirme aracı).

    python -m venv <geçici klasör> ; pip install tink==1.16.1
    python tink_check.py vectors <çıktı.json>            Tink ile örnek dosyalar üretir
    python tink_check.py decrypt <girdi.json>            Mulip'in ürettiği dosyaları Tink ile açar
"""
import base64
import hashlib
import io
import json
import sys
import uuid

import tink
from tink import aead, cleartext_keyset_handle, streaming_aead
from tink.proto import aes_gcm_pb2
from tink.proto import aes_gcm_hkdf_streaming_pb2 as streaming_pb2
from tink.proto import common_pb2, tink_pb2


def primitive(key: bytes, segment_size: int):
    value = streaming_pb2.AesGcmHkdfStreamingKey(version=0, key_value=key)
    value.params.ciphertext_segment_size = segment_size
    value.params.derived_key_size = 32
    value.params.hkdf_hash_type = common_pb2.SHA256
    keyset = tink_pb2.Keyset(primary_key_id=1)
    entry = keyset.key.add(key_id=1, status=tink_pb2.ENABLED, output_prefix_type=tink_pb2.RAW)
    entry.key_data.type_url = "type.googleapis.com/google.crypto.tink.AesGcmHkdfStreamingKey"
    entry.key_data.value = value.SerializeToString()
    entry.key_data.key_material_type = tink_pb2.KeyData.SYMMETRIC
    reader = tink.BinaryKeysetReader(keyset.SerializeToString())
    return cleartext_keyset_handle.read(reader).primitive(streaming_aead.StreamingAead)


def plaintext(length: int) -> bytes:
    return bytes((i * 31 + (i >> 8)) & 255 for i in range(length))


class Sink(io.BytesIO):
    def close(self):  # Tink hedef akışı kapatır; içerik sonra okunur.
        self.content = self.getvalue()
        super().close()


def vectors(path: str):
    # 256 baytlık parçalarda ilk parça 200, diğerleri 240 bayt taşır: sınırların iki yanı da denenir.
    result = []
    for length in (0, 1, 199, 200, 201, 440, 441, 1000):
        key = hashlib.sha256(b"mulip-test-key-%d" % length).digest()
        ad = b"mulip-test-%d" % length
        sink = Sink()
        with primitive(key, 256).new_encrypting_stream(sink, ad) as stream:
            stream.write(plaintext(length))
        result.append({"segmentSize": 256, "length": length, "key": b64(key), "associatedData": b64(ad), "ciphertext": b64(sink.content)})
    with open(path, "w", encoding="utf-8", newline="\n") as file:
        json.dump(result, file, indent=1)
        file.write("\n")
    print(len(result), "ornek yazildi")


def decrypt(path: str):
    with open(path, encoding="utf-8") as file:
        items = json.load(file)
    for item in items:
        content = base64.b64decode(item["ciphertext"])
        if "masterKey" in item:
            key, ad, content = open_file(item, content)
        else:
            key, ad = base64.b64decode(item["key"]), base64.b64decode(item["associatedData"])
        stream = primitive(key, item["segmentSize"]).new_decrypting_stream(io.BytesIO(content), ad)
        with stream:
            assert stream.read() == plaintext(item["length"]), item["length"]
    print(len(items), "Mulip dosyasi Tink ile acildi")


def aes_gcm(key: bytes):
    value = aes_gcm_pb2.AesGcmKey(version=0, key_value=key)
    keyset = tink_pb2.Keyset(primary_key_id=1)
    entry = keyset.key.add(key_id=1, status=tink_pb2.ENABLED, output_prefix_type=tink_pb2.RAW)
    entry.key_data.type_url = "type.googleapis.com/google.crypto.tink.AesGcmKey"
    entry.key_data.value = value.SerializeToString()
    entry.key_data.key_material_type = tink_pb2.KeyData.SYMMETRIC
    return cleartext_keyset_handle.read(tink.BinaryKeysetReader(keyset.SerializeToString())).primitive(aead.Aead)


def open_file(item, content: bytes):
    """Mulip dosyasının başındaki 150 baytlık anahtar bölümünü, belgedeki düzene göre açar."""
    account, kind = uuid.UUID(item["account"]).bytes, item["kind"].encode()
    blob, prefix = content[:150], content[:30]
    dek = aes_gcm(base64.b64decode(item["masterKey"])).decrypt(blob[30:90], prefix + account + b"key|" + kind + b"-key")
    file_key = aes_gcm(dek).decrypt(blob[90:], prefix + account + b"content|" + kind + b"-key")
    file_id = uuid.UUID(item["file"]).bytes
    assert prefix[14:] == file_id
    return file_key, account + file_id + kind, content[150:]


def b64(data: bytes) -> str:
    return base64.b64encode(data).decode()


streaming_aead.register()
aead.register()
{"vectors": vectors, "decrypt": decrypt}[sys.argv[1]](sys.argv[2])
