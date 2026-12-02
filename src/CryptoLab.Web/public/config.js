window.APP_CONFIG = {
  // Web API на іншому origin: CORS налаштовано на боці API
  apiUrl: "http://localhost:5080/api",
  keycloak: {
    url: "http://localhost:8080",
    realm: "oidc-lab",
    clientId: "lab-spa",
  },
};
