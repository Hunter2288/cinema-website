const localHosts = new Set(["localhost", "127.0.0.1"]);
const defaultApiBaseUrl = localHosts.has(window.location.hostname)
  ? "http://localhost:5289/api"
  : "https://cinema-website-fuji.onrender.com/api";

window.APP_CONFIG = {
  ...window.APP_CONFIG,
  apiBaseUrl: window.APP_CONFIG?.apiBaseUrl || defaultApiBaseUrl
};
