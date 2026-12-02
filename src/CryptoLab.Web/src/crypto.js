// Браузерна криптографія, сумісна з сервером (.NET):
// RSA-2048 OAEP-SHA256, AES-256-CBC (PKCS7), SHA-256, усе у Base64, текст UTF-8.
const enc = new TextEncoder();
const dec = new TextDecoder();

export const toB64 = (bytes) => {
  let s = "";
  for (const b of new Uint8Array(bytes)) s += String.fromCharCode(b);
  return btoa(s);
};
export const fromB64 = (b64) => Uint8Array.from(atob(b64.trim()), (c) => c.charCodeAt(0));

// DER-довжина (ASN.1)
const derLen = (n) => {
  if (n < 0x80) return [n];
  const bytes = [];
  while (n > 0) {
    bytes.unshift(n & 0xff);
    n >>= 8;
  }
  return [0x80 | bytes.length, ...bytes];
};

// Сервер віддає ключ у форматі PKCS#1 (ExportRSAPublicKey), а WebCrypto приймає
// лише SPKI (SubjectPublicKeyInfo). Тому обгортаємо PKCS#1 у SPKI-заголовок.
export function pkcs1ToSpki(pkcs1) {
  const algId = [0x30, 0x0d, 0x06, 0x09, 0x2a, 0x86, 0x48, 0x86, 0xf7, 0x0d, 0x01, 0x01, 0x01, 0x05, 0x00];
  const bitStringBody = [0x00, ...pkcs1];
  const bitString = [0x03, ...derLen(bitStringBody.length), ...bitStringBody];
  const body = [...algId, ...bitString];
  return new Uint8Array([0x30, ...derLen(body.length), ...body]);
}

export async function rsaEncrypt(publicKeyB64, plainText) {
  const key = await crypto.subtle.importKey(
    "spki",
    pkcs1ToSpki(fromB64(publicKeyB64)),
    { name: "RSA-OAEP", hash: "SHA-256" },
    false,
    ["encrypt"],
  );
  const data = await crypto.subtle.encrypt({ name: "RSA-OAEP" }, key, enc.encode(plainText));
  return toB64(data);
}

// Нова AES-сесія: ключ 32 байти, IV 16 байт. Ключі лишаються в пам'яті, у журнал не потрапляють.
export async function newAesSession() {
  const keyBytes = crypto.getRandomValues(new Uint8Array(32));
  const iv = crypto.getRandomValues(new Uint8Array(16));
  const cryptoKey = await crypto.subtle.importKey("raw", keyBytes, "AES-CBC", false, ["encrypt", "decrypt"]);
  return {
    id: crypto.randomUUID(),
    cryptoKey,
    iv,
    // для SessionInitPayload (формат як у C#-моделі, імена з великої літери)
    payloadJson: (id) => JSON.stringify({ SessionId: id, Key: toB64(keyBytes), IV: toB64(iv) }),
  };
}

export async function aesEncrypt(session, plainText) {
  const data = await crypto.subtle.encrypt({ name: "AES-CBC", iv: session.iv }, session.cryptoKey, enc.encode(plainText));
  return toB64(data);
}

export async function aesDecrypt(session, cipherB64) {
  const data = await crypto.subtle.decrypt({ name: "AES-CBC", iv: session.iv }, session.cryptoKey, fromB64(cipherB64));
  return dec.decode(data);
}

export async function sha256B64(text) {
  return toB64(await crypto.subtle.digest("SHA-256", enc.encode(text)));
}
