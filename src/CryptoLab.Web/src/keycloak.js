import Keycloak from "keycloak-js";

const cfg = (window.APP_CONFIG && window.APP_CONFIG.keycloak) || {
  url: "http://localhost:8080",
  realm: "oidc-lab",
  clientId: "lab-spa",
};

// url / realm / clientId з завдання 3
export const keycloak = new Keycloak(cfg);

let initPromise = null;
// check-sso: сторінка "/" лишається публічною, але якщо сесія Keycloak є, користувач буде залогінений.
// pkceMethod S256 => Authorization Code Flow + PKCE; responseMode query => code приходить у query.
export function initKeycloak() {
  if (!initPromise) {
    initPromise = keycloak.init({
      onLoad: "check-sso",
      pkceMethod: "S256",
      responseMode: "query",
      checkLoginIframe: false,
    });
  }
  return initPromise;
}

const origin = window.location.origin + "/";
export const register = () => keycloak.register({ redirectUri: origin });
export const login = () => keycloak.login({ redirectUri: origin });
export const logout = () => keycloak.logout({ redirectUri: origin });

// ім'я користувача беремо з ID token
export const userName = () => {
  const t = keycloak.idTokenParsed || {};
  return t.name || t.preferred_username || t.email || "користувач";
};
