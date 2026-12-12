import http from 'k6/http';
import { check, sleep } from 'k6';

const frontendUrl = (__ENV.FRONTEND_BASE_URL || 'http://127.0.0.1:5500').replace(/\/$/, '');
const apiUrl = (__ENV.API_BASE_URL || 'http://127.0.0.1:5289/api').replace(/\/$/, '');
const movieId = __ENV.MOVIE_ID || '1';

export const options = {
  stages: [
    { duration: '30s', target: 100 },
    { duration: '2m', target: 100 },
    { duration: '30s', target: 0 },
  ],
  thresholds: {
    http_req_duration: ['p(90)<3000'],
    http_req_failed: ['rate<0.01'],
  },
};

export default function () {
  const pages = http.batch([
    ['GET', `${frontendUrl}/index.html`],
    ['GET', `${frontendUrl}/catalog.html`],
    ['GET', `${frontendUrl}/film.html?id=${movieId}`],
  ]);

  check(pages[0], { 'home page responds successfully': response => response.status === 200 });
  check(pages[1], { 'catalog page responds successfully': response => response.status === 200 });
  check(pages[2], { 'movie page responds successfully': response => response.status === 200 });

  const apiResponses = http.batch([
    ['GET', `${apiUrl}/movies`],
    ['GET', `${apiUrl}/movies/${movieId}`],
    ['GET', `${apiUrl}/sessions?movieId=${movieId}`],
  ]);

  check(apiResponses[0], { 'catalog API responds successfully': response => response.status === 200 });
  check(apiResponses[1], { 'movie API responds successfully': response => response.status === 200 });
  check(apiResponses[2], { 'session API responds successfully': response => response.status === 200 });

  sleep(1);
}
