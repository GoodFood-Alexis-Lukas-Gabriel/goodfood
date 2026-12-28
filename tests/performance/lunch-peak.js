// Joue le pic de midi avec k6 : des visiteurs regardent la carte pendant que d'autres
// commandent. run-lunch-peak.sh, à côté, lance ce fichier et lui donne les variables
// d'environnement : LOAD, PUBLIC_URL, WEB_ORIGIN, NODE_ADDRESS et DEMO_PASSWORD.
//
// k6 finit au rouge (code 99) quand une requête d'un visiteur échoue, quand une réponse n'est
// pas celle attendue, ou quand trop de réponses de l'essai complet sont lentes. La connexion et
// la mise en route, dans setup(), ne comptent pas.
import http from 'k6/http';
import { randomBytes, sha256 } from 'k6/crypto';
import { b64encode } from 'k6/encoding';
import { check, sleep } from 'k6';
import { Counter } from 'k6/metrics';

const { LOAD, PUBLIC_URL, WEB_ORIGIN, NODE_ADDRESS, DEMO_PASSWORD } = __ENV;

const LOADS = {
  // Une montée, deux minutes de pic, puis assez de calme pour voir partir les copies.
  full: {
    visitors: 500,
    ordersPerSecond: 2,
    firstVisitsPerSecond: 1,
    stages: [
      { visitsPerSecond: 5, seconds: 10 },
      { visitsPerSecond: 100, seconds: 30 },
      { visitsPerSecond: 100, seconds: 120 },
      { visitsPerSecond: 2, seconds: 5 },
      { visitsPerSecond: 2, seconds: 165 },
    ],
    // Pour 95 % des réponses. Au-delà d'une seconde, une personne perd le fil de ce qu'elle
    // faisait (docs/recherches/kubernetes-autoscaling.md).
    responseLimitMs: 1000,
  },
  // Celle de la CD, dont le cluster n'a que 2 CPU : rien ne doit échouer, aucune copie ne s'ajoute.
  short: {
    visitors: 20,
    ordersPerSecond: 1,
    firstVisitsPerSecond: 2,
    stages: [{ visitsPerSecond: 2, seconds: 20 }],
    // Pas de limite tant que les temps de cette machine ne sont pas connus.
    responseLimitMs: null,
  },
};
const load = LOADS[LOAD];
const loadSeconds = load.stages.reduce((total, stage) => total + stage.seconds, 0);

// Une visite garde sa connexion : une connexion par lecture viderait la réserve de ports du
// nœud, et les réponses attendraient (docs/recherches/kubernetes-autoscaling.md).
const MENU_READS_PER_VISIT = 10;
const ORDERING_VISITORS = 20;

const CLIENT_ID = 'goodfood-web';
const LOGIN_REDIRECT_URI = `${WEB_ORIGIN}/callback`;
const KEYCLOAK_URL = `${PUBLIC_URL}/realms/goodfood/protocol/openid-connect`;
const TOKEN_MARGIN_SECONDS = 60;

// Au-delà, le Mock de paiement refuse (services/payment-service/README.md).
const PAYMENT_MOCK_LIMIT_EUROS = 100;

// Juste après une installation, une première réponse peut dépasser les 10 s de la gateway.
const WARM_UP_ATTEMPTS = 5;
const WARM_UP_PAUSE_SECONDS = 5;

const createdOrders = new Counter('created_orders');
const DOUBLE_CLICK_CHECK = 'double clic : une seule commande';

// L'étiquette des visiteurs écarte les requêtes de setup(), lentes juste après une installation.
const visitorTraffic = { traffic: 'visitors' };
const MENU_DURATION = 'http_req_duration{traffic:visitors,name:carte}';
const ORDER_DURATION = 'http_req_duration{traffic:visitors,name:commande}';
// k6 ne garde une mesure par étiquette que si un seuil la demande. Sans limite, le seuil est
// donc une condition toujours vraie : le temps s'affiche, sans effet sur le résultat.
const hasResponseLimit = load.responseLimitMs !== null;
const responseThreshold = hasResponseLimit ? [`p(95)<=${load.responseLimitMs}`] : ['max>=0'];

export const options = {
  // Les adresses restent celles du navigateur, dont dépendent le jeton et les cookies de
  // Keycloak, mais les requêtes vont droit au nœud, sans tunnel.
  hosts: { [PUBLIC_URL.replace(/^https?:\/\//, '')]: NODE_ADDRESS },
  // Une connexion neuve à chaque visite : les copies qui arrivent reçoivent ainsi leur part.
  noVUConnectionReuse: true,
  // Plus que tous les essais de la mise en route, s'ils échouent chacun au bout de 10 s.
  setupTimeout: '5m',
  scenarios: {
    menu: {
      exec: 'readMenu',
      executor: 'ramping-arrival-rate',
      startRate: load.firstVisitsPerSecond,
      timeUnit: '1s',
      preAllocatedVUs: load.visitors,
      stages: load.stages.map((stage) => ({ target: stage.visitsPerSecond, duration: `${stage.seconds}s` })),
      tags: visitorTraffic,
    },
    orders: {
      exec: 'placeOrder',
      executor: 'constant-arrival-rate',
      rate: load.ordersPerSecond,
      timeUnit: '1s',
      duration: `${loadSeconds}s`,
      preAllocatedVUs: ORDERING_VISITORS,
      tags: visitorTraffic,
    },
  },
  thresholds: {
    'http_req_failed{traffic:visitors}': ['rate==0'],
    'checks{traffic:visitors}': ['rate==1'],
    [MENU_DURATION]: responseThreshold,
    [ORDER_DURATION]: responseThreshold,
  },
  summaryTrendStats: ['med', 'p(95)', 'p(99)', 'max'],
};

export function setup() {
  const { access_token: accessToken, refresh_token: refreshToken } = retryWhileWarmingUp(logIn);
  const { menuUrl, restaurantId } = retryWhileWarmingUp(() => findRestaurant(accessToken));
  const itemId = retryWhileWarmingUp(() => findAffordableItem(accessToken, menuUrl));

  // La même clé à chaque essai : une commande créée malgré une réponse perdue n'en fait pas une
  // seconde.
  const firstOrder = orderRequest({ accessToken, restaurantId, itemId });
  retryWhileWarmingUp(() => requireStatus('commande', http.batch([firstOrder])[0], [200, 201]));

  return { refreshToken, menuUrl, restaurantId, itemId, loadStartedAt: new Date().toISOString() };
}

export function readMenu({ refreshToken, menuUrl }) {
  const accessToken = currentAccessToken(refreshToken);
  if (accessToken === null) return;

  for (let read = 0; read < MENU_READS_PER_VISIT; read++) {
    const answer = http.get(menuUrl, { headers: bearer(accessToken), tags: { name: 'carte' } });
    checkAnswers('carte servie', [answer], answer.status === 200);
  }
}

// Un double clic : la même commande part deux fois en même temps, avec la même clé. Order doit
// en créer une seule, et rendre la même aux deux envois.
export function placeOrder({ refreshToken, restaurantId, itemId }) {
  const accessToken = currentAccessToken(refreshToken);
  if (accessToken === null) return;

  const order = orderRequest({ accessToken, restaurantId, itemId });
  const answers = http.batch([order, order]);
  const created = answers.filter((answer) => answer.status === 201);
  const alreadyThere = answers.filter((answer) => answer.status === 200);
  createdOrders.add(created.length);

  const bothAccepted = created.length + alreadyThere.length === answers.length;
  const createdOnce = created.length === 1 && alreadyThere.length === 1;
  const createdId = createdOnce ? readOrderId(created[0]) : null;
  const sameOrder = createdId !== null && createdId === readOrderId(alreadyThere[0]);
  checkAnswers('commande acceptée', answers, bothAccepted);
  checkAnswers(DOUBLE_CLICK_CHECK, answers, sameOrder);
}

// Rend null pour une réponse illisible : l'erreur de json() arrêterait la visite sans rien
// compter, et l'essai resterait au vert.
function readOrderId(answer) {
  try {
    return answer.json('id') ?? null;
  } catch {
    return null;
  }
}

// Le parcours du site : page de connexion, mot de passe, puis échange du code contre un jeton
// (code et PKCE).
function logIn() {
  const codeVerifier = b64encode(randomBytes(48), 'rawurl');
  const query = {
    client_id: CLIENT_ID,
    response_type: 'code',
    scope: 'openid',
    redirect_uri: LOGIN_REDIRECT_URI,
    code_challenge: sha256(codeVerifier, 'base64rawurl'),
    code_challenge_method: 'S256',
  };
  const search = Object.entries(query).map(([name, value]) => `${name}=${encodeURIComponent(value)}`).join('&');
  // Des cookies neufs à chaque essai : avec ceux d'une connexion à moitié faite, Keycloak ne
  // montrerait plus sa page.
  const jar = new http.CookieJar();

  const loginPage = requireStatus('page de connexion', http.get(`${KEYCLOAK_URL}/auth?${search}`, { jar }), [200]);
  const loginFormUrl = loginPage.html().find('form').attr('action');
  // Un vrai navigateur envoie « Origin: null » avec ce formulaire.
  const loginAnswer = http.post(loginFormUrl, { username: 'demo-client', password: DEMO_PASSWORD },
    { jar, redirects: 0, headers: { Origin: 'null' } });
  // Un mauvais mot de passe ramène la page de connexion, avec un 200 au lieu du renvoi vers le site.
  requireStatus('mot de passe de demo-client', loginAnswer, [302, 303]);
  const code = /[?&]code=([^&]+)/.exec(loginAnswer.headers.Location)[1];

  return requireStatus('échange du code', http.post(`${KEYCLOAK_URL}/token`, {
    client_id: CLIENT_ID,
    grant_type: 'authorization_code',
    code: decodeURIComponent(code),
    redirect_uri: LOGIN_REDIRECT_URI,
    code_verifier: codeVerifier,
  }), [200]).json();
}

function findRestaurant(accessToken) {
  const restaurantsUrl = `${PUBLIC_URL}/catalog/restaurants`;
  const answer = requireStatus('liste des restaurants', http.get(restaurantsUrl, { headers: bearer(accessToken) }), [200]);
  const [restaurant] = answer.json();
  if (restaurant === undefined) throw new Error('Catalog n’a aucun restaurant');
  return { restaurantId: restaurant.id, menuUrl: `${restaurantsUrl}/${restaurant.id}/menu` };
}

function findAffordableItem(accessToken, menuUrl) {
  const menu = requireStatus('carte', http.get(menuUrl, { headers: bearer(accessToken) }), [200]).json();
  const affordableItem = menu.find((item) => item.isAvailable && item.price <= PAYMENT_MOCK_LIMIT_EUROS);
  if (affordableItem === undefined) {
    throw new Error(`aucun plat disponible à ${PAYMENT_MOCK_LIMIT_EUROS} € ou moins`);
  }
  return affordableItem.id;
}

function orderRequest({ accessToken, restaurantId, itemId }) {
  return {
    method: 'POST',
    url: `${PUBLIC_URL}/orders`,
    body: JSON.stringify({
      restaurantId,
      items: [{ menuItemId: itemId, quantity: 1 }],
      deliveryAddress: { street: '8 place du Théâtre', postalCode: '59800', city: 'Lille', country: 'FR' },
    }),
    params: {
      headers: {
        ...bearer(accessToken),
        'Content-Type': 'application/json',
        'Idempotency-Key': crypto.randomUUID(),
      },
      tags: { name: 'commande' },
    },
  };
}

function bearer(accessToken) {
  return { Authorization: `Bearer ${accessToken}` };
}

// k6 donne à chaque visiteur sa propre copie de ces trois variables.
let visitorToken = null;
let visitorTokenRenewalTime = 0;
let visitorShowedAFailure = false;

// Un jeton ne vit que quelques minutes, moins que l'essai. Chaque visiteur renouvelle le sien à
// partir de la connexion de setup() : une connexion par visiteur chargerait Keycloak, dans le
// cluster qu'on mesure.
function currentAccessToken(refreshToken) {
  if (Date.now() < visitorTokenRenewalTime) return visitorToken;

  const answer = http.post(`${KEYCLOAK_URL}/token`,
    { client_id: CLIENT_ID, grant_type: 'refresh_token', refresh_token: refreshToken },
    { tags: { name: 'jeton' } });
  if (!checkAnswers('jeton renouvelé', [answer], answer.status === 200)) return null;

  const { access_token: accessToken, expires_in: lifetimeSeconds } = answer.json();
  visitorToken = accessToken;
  visitorTokenRenewalTime = Date.now() + (lifetimeSeconds - TOKEN_MARGIN_SECONDS) * 1000;
  return visitorToken;
}

// Montre la première mauvaise réponse de chaque visiteur : au pic, toutes les montrer noierait la
// cause.
function checkAnswers(expectation, answers, isMet) {
  check(answers, { [expectation]: () => isMet });
  if (!isMet && !visitorShowedAFailure) {
    visitorShowedAFailure = true;
    console.error(`« ${expectation} » manqué : ${answers.map(describeStatus).join(', ')}`);
  }
  return isMet;
}

function requireStatus(step, answer, expectedStatuses) {
  if (!expectedStatuses.includes(answer.status)) throw new Error(`${step} : ${describeStatus(answer)}`);
  return answer;
}

// Sans l'adresse ni le corps : ils peuvent porter un code de connexion ou un jeton.
function describeStatus(answer) {
  return answer.status === 0 ? `pas de réponse (erreur ${answer.error_code} de k6)` : `statut ${answer.status}`;
}

function retryWhileWarmingUp(step) {
  for (let attempt = 1; attempt < WARM_UP_ATTEMPTS; attempt++) {
    try {
      return step();
    } catch (error) {
      console.warn(`Mise en route, essai ${attempt} sur ${WARM_UP_ATTEMPTS} : ${error.message}`);
      sleep(WARM_UP_PAUSE_SECONDS);
    }
  }
  return step();
}

// summary.json ne reprend que les mesures : `data` porte aussi ce que rend setup(), jeton compris.
export function handleSummary(data) {
  const metrics = Object.fromEntries(Object.entries(data.metrics).map(([name, metric]) => [name, metric.values]));
  const loadStartedAt = data.setup_data?.loadStartedAt ?? null;
  return {
    'summary.json': `${JSON.stringify({ load: LOAD, loadStartedAt, metrics }, null, 2)}\n`,
    stdout: `\n${describeLoad(loadStartedAt, metrics, data.root_group.checks).join('\n')}\n`,
  };
}

function describeLoad(loadStartedAt, metrics, checks) {
  if (loadStartedAt === null) return ['La charge n’est pas partie : la mise en route a échoué.'];

  // Dans une mesure de k6 qui compte des échecs, `passes` est le nombre de requêtes en échec.
  const { passes: failedRequests, fails: goodRequests } = metrics['http_req_failed{traffic:visitors}'];
  const doubleClickCheck = checks.find(({ name }) => name === DOUBLE_CLICK_CHECK);
  const doubleClicks = doubleClickCheck ? doubleClickCheck.passes + doubleClickCheck.fails : 0;
  const failedChecks = checks.filter(({ fails }) => fails > 0);
  return [
    `Requêtes des visiteurs : ${failedRequests + goodRequests}, dont ${failedRequests} en échec`,
    `Commandes créées       : ${metrics.created_orders?.count ?? 0}, pour ${doubleClicks} doubles clics`,
    ...failedChecks.map(({ name, passes, fails }) => `Contrôle manqué        : « ${name} », ${fails} fois sur ${passes + fails}`),
    hasResponseLimit
      ? `Temps de réponse, 95 % attendus en ${load.responseLimitMs} ms au plus :`
      : 'Temps de réponse, sans effet sur le résultat :',
    `  carte     : ${describeDuration(metrics[MENU_DURATION])}`,
    `  commandes : ${describeDuration(metrics[ORDER_DURATION])}`,
    'Visites et commandes pas parties, faute de visiteur libre, sans effet sur le résultat : '
      + `${metrics.dropped_iterations?.count ?? 0}`,
  ];
}

function describeDuration(duration) {
  const isTooSlow = hasResponseLimit && duration['p(95)'] > load.responseLimitMs;
  const [half, most, longest] = [duration.med, duration['p(95)'], duration.max].map(Math.round);
  return `${isTooSlow ? 'TROP LENT, ' : ''}la moitié en ${half} ms au plus, 95 % en ${most} ms au plus, la plus longue ${longest} ms`;
}
