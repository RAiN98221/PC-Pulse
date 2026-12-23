export const defaults = {
  mode: "day", theme: "system", hour12: true, schedule: null, alarmTimes: [], autoDay: false
};

export const suggestedSchedule = {
  days: [1, 2, 3, 4, 5], start: "09:00", end: "17:00", breakStart: "", breakEnd: ""
};

const minutes = time => Number(time.slice(0, 2)) * 60 + Number(time.slice(3));
const validTime = time => typeof time === "string" && /^([01]\d|2[0-3]):[0-5]\d$/.test(time);
const offset = (time, start) => (minutes(time) - minutes(start) + 1440) % 1440;

export function scheduleError(schedule) {
  const { days, start, end, breakStart, breakEnd } = schedule;
  if (!Array.isArray(days) || !days.length || days.some(day => !Number.isInteger(day) || day < 0 || day > 6)) {
    return "Select at least one workday.";
  }
  if (!validTime(start) || !validTime(end) || start === end) {
    return "Enter different start and end times.";
  }
  if (breakStart || breakEnd) {
    if (!validTime(breakStart) || !validTime(breakEnd)) return "Enter both break times.";
    const from = offset(breakStart, start);
    const to = offset(breakEnd, start);
    if (!(from < to && to <= offset(end, start)) || (from === 0 && to === offset(end, start))) {
      return "Schedule the break within the shift and leave some working time.";
    }
  }
  return "";
}

function at(date, dayOffset, minute = 0) {
  return new Date(date.getFullYear(), date.getMonth(), date.getDate() + dayOffset, 0, minute).getTime();
}

export function dayProgress(now) {
  const start = at(now, 0);
  const end = at(now, 1);
  return { percent: 100 * (now - start) / (end - start), start, end };
}

function shiftOn(date, day, schedule) {
  const startMinute = minutes(schedule.start);
  const start = at(date, day, startMinute);
  const end = at(date, day, startMinute + offset(schedule.end, schedule.start));
  // Local times inside a spring-forward gap normalize forward. Clamp a
  // normalized break to the actual shift and discard empty intervals.
  const bound = time => Math.min(end, Math.max(start, time));
  const range = schedule.breakStart ? [
    bound(at(date, day, startMinute + offset(schedule.breakStart, schedule.start))),
    bound(at(date, day, startMinute + offset(schedule.breakEnd, schedule.start)))
  ] : null;
  const pause = range && range[0] < range[1] && range[1] - range[0] < end - start ? range : null;
  return { start, end, pause };
}

// Scheduled shifts from yesterday through next week, in start order. Each is
// { start, end, pause } with timestamps; pause is [start, end] or null.
export function scheduledShifts(now, schedule) {
  if (!schedule || scheduleError(schedule)) return [];
  const shifts = [];
  for (let day = -1; day <= 8; day++) {
    const weekday = new Date(at(now, day, 720)).getDay();
    if (schedule.days.includes(weekday)) {
      const shift = shiftOn(now, day, schedule);
      if (shift.end > shift.start) shifts.push(shift);
    }
  }
  return shifts;
}

// `shift` is the shift the timeline bar shows: the current one, today's
// upcoming or finished one, or the next one on a day off.
export function workdayProgress(now, schedule) {
  if (!schedule || scheduleError(schedule)) return { state: "setup" };
  const shifts = scheduledShifts(now, schedule);
  const today = at(now, 0);
  const tomorrow = at(now, 1);
  const active = shifts.find(shift => shift.start <= now && now < shift.end);
  if (active) {
    const { start, end, pause } = active;
    const breakLength = pause ? pause[1] - pause[0] : 0;
    const breakElapsed = pause ? Math.max(0, Math.min(breakLength, now - pause[0])) : 0;
    const onBreak = pause && pause[0] <= now && now < pause[1];
    return { state: onBreak ? "break" : "working", end, resume: pause?.[1], shift: active,
      percent: 100 * (now - start - breakElapsed) / (end - start - breakLength) };
  }
  const next = shifts.find(shift => shift.start > now);
  if (next?.start < tomorrow) return { state: "before", next: next.start, shift: next, percent: 0 };
  const finished = shifts.filter(shift => shift.end >= today && shift.end <= now).pop();
  return { state: finished ? "finished" : "off", next: next?.start, shift: finished ?? next,
    percent: finished ? 100 : 0 };
}

export const timelineBlocks = 48;

// Work time elapsed inside [from, to] by `time`, excluding the paused range.
function workedBy(time, from, to, pause) {
  const clamped = Math.min(to, Math.max(from, time));
  const paused = pause ? Math.max(0, Math.min(clamped, pause[1]) - pause[0]) : 0;
  return clamped - from - paused;
}

// The 48 blocks of the timeline bar over [from, to]. `lit` is 0–1 (the
// current block is partly lit), `color` is the palette position (0–1),
// which follows worked time when a pause is given.
export function timelineBlocksFor(now, from, to, pause = null) {
  const span = to - from;
  const total = workedBy(to, from, to, pause);
  const blocks = [];
  for (let index = 0; index < timelineBlocks; index++) {
    const start = from + span * index / timelineBlocks;
    const end = from + span * (index + 1) / timelineBlocks;
    const middle = (start + end) / 2;
    blocks.push({
      start, end,
      lit: Math.max(0, Math.min(1, (now - start) / (end - start))),
      current: start <= now && now < end,
      paused: Boolean(pause && pause[0] <= middle && middle < pause[1]),
      color: total > 0 ? workedBy(middle, from, to, pause) / total : 0
    });
  }
  return blocks;
}

// Local clock times in [from, to] whose minutes are a multiple of `step`,
// e.g. every hour (60) or every half hour (30). Stepping by real elapsed time
// keeps a repeated or skipped daylight saving hour visible.
export function scaleMarks(from, to, step) {
  const first = new Date(from);
  first.setSeconds(0, 0);
  const remainder = first.getMinutes() % step;
  let time = first.getTime() + (remainder ? (step - remainder) * 60000 : 0);
  if (time < from) time += step * 60000;
  const marks = [];
  for (; time <= to; time += step * 60000) {
    const date = new Date(time);
    if (date.getMinutes() % step === 0) marks.push({ time, hour: date.getHours(), minute: date.getMinutes() });
  }
  return marks;
}

// Timestamps of daily "HH:MM" alarm times that fall inside [from, to].
export function alarmsBetween(alarmTimes, from, to) {
  const found = [];
  const base = new Date(from);
  for (const value of alarmTimes ?? []) {
    if (!validTime(value)) continue;
    for (let day = 0; at(base, day) <= to; day++) {
      const time = at(base, day, minutes(value));
      if (time >= from && time <= to) found.push(time);
    }
  }
  return found.sort((a, b) => a - b);
}

export function duration(milliseconds) {
  const total = Math.max(0, Math.ceil(milliseconds / 60000));
  const days = Math.floor(total / 1440);
  const hours = Math.floor(total / 60) % 24;
  const mins = total % 60;
  return [days && `${days}d`, hours && `${hours}h`, (mins || !total) && `${mins}m`].filter(Boolean).join(" ");
}

export function formatTime(time, hour12, { seconds = false } = {}) {
  return new Intl.DateTimeFormat(undefined, {
    hour: "numeric", minute: "2-digit", second: seconds ? "2-digit" : undefined,
    hourCycle: hour12 ? "h12" : "h23"
  }).format(time);
}

// The blue → purple → red palette at `position` (0–1).
export function progressColor(position, dark) {
  const palette = dark
    ? [[66, 133, 255], [161, 95, 235], [255, 69, 79]]
    : [[29, 93, 191], [116, 58, 191], [197, 32, 52]];
  const clamped = Math.max(0, Math.min(1, position));
  const segment = clamped < 0.5 ? 0 : 1;
  const mix = clamped * 2 - segment;
  const channels = palette[segment].map((channel, index) =>
    Math.round(channel + (palette[segment + 1][index] - channel) * mix));
  return `rgb(${channels.join(", ")})`;
}

// With autoDay on (Settings: "Show the day after work"), Workday mode shows the
// whole day once today's shift is over and on days off; the saved mode stays
// Workday, so the shift is back the next working day. Returns "finished" or
// "off" while that applies, otherwise null. autoDayTags label the two cases.
export const autoDayTags = { finished: "Shift done", off: "Day off" };
export function autoDayReason(now, mode, schedule, autoDay) {
  if (mode !== "workday" || !autoDay) return null;
  const { state } = workdayProgress(now, schedule);
  return state === "finished" || state === "off" ? state : null;
}

// The percent the toolbar icon, its tooltip and the logo show for the saved
// mode (or the day, while autoDay applies): rounded like the popup, so they all agree.
export function progressPercent(now, mode, schedule, autoDay = false) {
  const workday = mode === "workday" && !autoDayReason(now, mode, schedule, autoDay);
  const progress = workday ? workdayProgress(now, schedule) : dayProgress(now);
  return Math.round(Math.max(0, Math.min(100, progress.percent ?? 0)));
}
