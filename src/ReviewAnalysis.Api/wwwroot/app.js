"use strict";

const CATEGORY_NAMES = {
  Bug: "Bugs and crashes",
  Performance: "Performance",
  Login: "Login and account",
  Pricing: "Pricing",
  Usability: "Usability",
  Support: "Customer support",
  DataSync: "Data loss and sync",
  AiQuality: "AI quality",
  MissingFeature: "Missing features",
  Ads: "Ads and pop-ups",
};
const POLL_INTERVAL_MS = 3000;
const PAGE_SIZE = 20;
const ALL_RATINGS = 5;
const LOW_RATINGS = 3;

const byId = (id) => document.getElementById(id);
const form = byId("import-form");
const importButton = byId("import-button");
const message = byId("message");
const progress = byId("progress");
const appFilter = byId("app-filter");
const appList = byId("app-list");
const report = byId("report");

let apps = [];
let isWatching = false;
let maxRating = LOW_RATINGS;

/** Calls the API and turns its ProblemDetails answers into readable errors. */
async function api(path, options) {
  const response = await fetch(`/api${path}`, options);
  const body = await response.json().catch(() => null);
  if (!response.ok) {
    const validationErrors = Object.values(body?.errors ?? {}).flat().join(" ");
    throw new Error(validationErrors || body?.detail || body?.title || `The request failed (${response.status}).`);
  }
  return body;
}

/** Creates an element. Review texts come from strangers, so text is always set as text and never as HTML. */
function element(tag, properties = {}, ...children) {
  const node = Object.assign(document.createElement(tag), properties);
  node.append(...children);
  return node;
}

const count = (number, noun) => `${number.toLocaleString("en")} ${noun}${number === 1 ? "" : "s"}`;
const selectedAppId = () => Number(location.hash.slice(1)) || null;

async function loadApps() {
  apps = await api("/apps");
  renderApps();
}

function renderApps() {
  const search = appFilter.value.trim().toLowerCase();
  const visible = apps.filter((app) => app.name.toLowerCase().includes(search));

  appList.replaceChildren(...visible.map((app) => {
    const link = element("a", { href: `#${app.id}` },
      element("span", { textContent: app.name }),
      element("span", { textContent: app.reviewCount.toLocaleString("en") }));
    if (app.id === selectedAppId()) {
      link.setAttribute("aria-current", "true");
    }
    return element("li", {}, link);
  }));
  if (visible.length === 0) {
    appList.append(element("li", { className: "muted", textContent: apps.length ? "No app matches." : "No apps yet." }));
  }
}

async function loadReport() {
  const id = selectedAppId();
  if (id === null) {
    return;
  }

  try {
    const data = await api(`/apps/${id}/report?maxRating=${maxRating}`);
    // The user may have chosen another app in the meantime.
    if (id === selectedAppId()) {
      renderReport(data);
    }
  } catch (error) {
    if (id === selectedAppId()) {
      report.replaceChildren(element("p", { textContent: error.message }));
    }
  }
}

function renderReport(data) {
  const title = element("h2", { textContent: data.appName });
  const ratingChoice = renderRatingChoice();
  const lowOnly = data.maxRating < ALL_RATINGS;
  if (data.classifiedReviews === 0) {
    const text = lowOnly ? "No classified review with 1 to 3 stars." : "No review has been classified yet.";
    report.replaceChildren(title, ratingChoice, element("p", { className: "muted", textContent: text }));
    return;
  }

  const largest = Math.max(...data.categories.map((category) => category.percentage));
  report.replaceChildren(
    title,
    ratingChoice,
    element("p", {
      textContent: `${count(data.classifiedReviews, "review")}${lowOnly ? " with 1 to 3 stars" : ""}, ${data.withoutCategoryPercentage}% without a known problem.`,
    }),
    element("p", { className: "muted", textContent: "A review can report several problems. Open a row to read examples." }),
    element("div", { className: "categories" },
      ...data.categories.map((category) => renderCategory(data.appId, category, largest))));
}

/** The model was only measured on reviews with up to three stars, so those are shown first. */
function renderRatingChoice() {
  const select = element("select", {},
    element("option", { value: LOW_RATINGS, textContent: "1 to 3 stars (recommended)" }),
    element("option", { value: ALL_RATINGS, textContent: "All ratings (praise may be miscounted)" }));
  select.value = maxRating;
  select.addEventListener("change", () => {
    maxRating = Number(select.value);
    loadReport();
  });
  return element("label", { className: "rating" }, "Reviews", select);
}

function renderCategory(appId, category, largest) {
  const bar = element("span", { className: "bar" });
  bar.style.width = `${(100 * category.percentage) / largest}%`;

  const name = element("span", {}, element("span", { className: "name", textContent: CATEGORY_NAMES[category.category] }));
  if (category.lowConfidence) {
    name.append(element("span", { className: "low", textContent: "Less reliable category" }));
  }

  const row = element("details", {},
    element("summary", {},
      name,
      element("span", { className: "track" }, bar),
      element("span", { className: "value", textContent: `${category.percentage}% (${category.count})` })),
    renderReviews(category.examples));

  if (category.count > category.examples.length) {
    row.append(renderMoreButton(appId, category, row));
  }
  return row;
}

function renderReviews(reviews) {
  return element("ul", { className: "reviews" }, ...reviews.map((review) =>
    element("li", {},
      element("strong", { textContent: review.title }),
      element("p", { textContent: review.content }),
      element("p", {
        className: "muted",
        textContent: [
          `${review.rating} of 5 stars`,
          review.version && `version ${review.version}`,
          new Date(review.reviewedAt).toLocaleDateString("en", { dateStyle: "medium" }),
        ].filter(Boolean).join(", "),
      }))));
}

/** The examples are the newest reviews, so the first page replaces them and later pages are added below. */
function renderMoreButton(appId, category, row) {
  const button = element("button", { type: "button", className: "more", textContent: `Show all ${category.count}` });
  let page = 0;

  button.addEventListener("click", async () => {
    button.disabled = true;
    try {
      const result = await api(
        `/apps/${appId}/reviews?category=${category.category}&maxRating=${maxRating}&page=${page + 1}&pageSize=${PAGE_SIZE}`);
      page++;
      const list = renderReviews(result.items);
      if (page === 1) {
        row.querySelector(".reviews").replaceWith(list);
      } else {
        row.querySelector(".reviews").append(...list.children);
      }
      button.textContent = "Show more";
      button.hidden = page * PAGE_SIZE >= result.totalCount;
    } catch (error) {
      button.textContent = `${error.message} Try again`;
    } finally {
      button.disabled = false;
    }
  });
  return button;
}

/** Follows the background classification until nothing is waiting, and keeps the open report up to date. */
async function watchClassification() {
  if (isWatching) {
    return;
  }

  isWatching = true;
  try {
    let lastPending = null;
    while (true) {
      const status = await api("/status");
      if (lastPending !== null && status.pending !== lastPending) {
        await loadReport();
      }
      lastPending = status.pending;
      if (status.pending === 0) {
        progress.textContent = "";
        return;
      }

      progress.textContent = status.embeddingServiceAvailable
        ? `Classifying, ${count(status.pending, "review")} left.`
        : `${count(status.pending, "review")} waiting: the local AI model is not running. Start Foundry Local (see the README); classification continues within a minute.`;
      await new Promise((resolve) => setTimeout(resolve, POLL_INTERVAL_MS));
    }
  } catch (error) {
    progress.textContent = error.message;
  } finally {
    isWatching = false;
  }
}

form.addEventListener("submit", async (event) => {
  event.preventDefault();
  importButton.disabled = true;
  message.textContent = "Fetching reviews from the App Store…";

  try {
    const result = await api("/imports/app-store", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ app: byId("app-input").value, country: byId("country-input").value }),
    });

    if (result.appId === null) {
      message.textContent = "Nobody has written a review for this app in this store. Try another store.";
      return;
    }

    message.textContent = result.added === 0
      ? "No new reviews since the last time."
      : `${count(result.added, "new review")} added.`;
    await loadApps();
    if (selectedAppId() === result.appId) {
      await loadReport();
    } else {
      location.hash = result.appId;
    }
    watchClassification();
  } catch (error) {
    message.textContent = error.message;
  } finally {
    importButton.disabled = false;
  }
});

appFilter.addEventListener("input", renderApps);
window.addEventListener("hashchange", () => {
  renderApps();
  loadReport();
});

loadApps().catch((error) => { message.textContent = error.message; });
loadReport();
watchClassification();
