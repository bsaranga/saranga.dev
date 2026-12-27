// <relative-time datetime="2024-02-29">February 29, 2024</relative-time>
//
// Progressive enhancement over server-rendered absolute dates. The
// element upgrades in place: relative text becomes the visible label,
// the absolute date stays in title/aria-label, and the datetime
// attribute is preserved as the machine-readable value.
//
// No build step — plain ES module.

const MINUTE = 60;
const HOUR = 60 * MINUTE;
const DAY = 24 * HOUR;
const MONTH = 30 * DAY;
const YEAR = 365 * DAY;

function relativeText(from, to) {
  const seconds = Math.round((to - from) / 1000);
  const abs = Math.abs(seconds);
  const future = seconds > 0;

  if (abs < MINUTE) return "just now";

  let value, unit;
  if (abs < HOUR) {
    value = Math.round(abs / MINUTE);
    unit = value === 1 ? "minute" : "minutes";
  } else if (abs < DAY) {
    value = Math.round(abs / HOUR);
    unit = value === 1 ? "hour" : "hours";
  } else if (abs < MONTH) {
    value = Math.round(abs / DAY);
    unit = value === 1 ? "day" : "days";
  } else if (abs < YEAR) {
    value = Math.round(abs / MONTH);
    unit = value === 1 ? "month" : "months";
  } else {
    value = Math.round(abs / YEAR);
    unit = value === 1 ? "year" : "years";
  }

  return future ? `in ${value} ${unit}` : `${value} ${unit} ago`;
}

function upgrade(el) {
  const raw = el.getAttribute("datetime");
  if (!raw) return;
  const date = new Date(raw + (raw.length === 10 ? "T00:00:00Z" : ""));
  if (Number.isNaN(date.getTime())) return;

  const absolute = date.toLocaleDateString(undefined, {
    year: "numeric",
    month: "long",
    day: "numeric",
    timeZone: "UTC",
  });

  el.setAttribute("title", absolute);
  el.setAttribute("aria-label", `${relativeText(date, new Date())} — ${absolute}`);
  el.textContent = relativeText(date, new Date());
}

function upgradeAll(root = document) {
  for (const el of root.querySelectorAll("relative-time[datetime]")) {
    upgrade(el);
  }
}

// htmx swaps content in without a full page load — re-upgrade after each swap.
document.body.addEventListener("htmx:afterSwap", (event) => upgradeAll(event.target));

upgradeAll();
setInterval(() => upgradeAll(), 60 * 60 * 1000);
