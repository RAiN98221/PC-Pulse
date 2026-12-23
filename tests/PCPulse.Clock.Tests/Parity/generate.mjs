// Writes vectors.json: what Progressive Day's own clock.mjs and alarms.mjs (copied here
// unchanged from the extension) answer for a spread of moments, schedules and time zones.
// ParityTests.cs checks that the C# port gives the same answers.
//
//   node generate.mjs > vectors.json
//
// Run it again only after copying a newer clock.mjs here. The moments are fixed, so the
// output is the same on any PC.
import * as clock from "./clock.mjs";
import { nextAlarmTime } from "./alarms.mjs";

const minute = 60000, hour = 3600000, day = 86400000;

// Zones with each kind of clock change: none, an hour either way in the north and the south,
// a half-hour offset, and a half-hour change. `changes` are the UTC dates of 2026's changes.
// `june` adds four ordinary days; one zone of each offset kind is enough for those.
const zones = [
  { zone: "UTC", changes: [], june: true },
  { zone: "America/New_York", changes: ["2026-03-08", "2026-11-01"], june: true },
  { zone: "Europe/London", changes: ["2026-03-29", "2026-10-25"] },
  { zone: "Asia/Kolkata", changes: [], june: true },
  { zone: "Australia/Lord_Howe", changes: ["2026-04-05", "2026-10-04"] }
];

const schedules = [
  { days: [1, 2, 3, 4, 5], start: "09:00", end: "17:00", breakStart: "", breakEnd: "" },
  { days: [1, 2, 3, 4, 5], start: "09:00", end: "17:30", breakStart: "12:00", breakEnd: "13:00" },
  // A night shift over midnight, with its break after midnight, weekends included.
  { days: [0, 1, 4, 5, 6], start: "22:00", end: "06:00", breakStart: "02:00", breakEnd: "02:30" },
  // Starts in the hour the clocks skip or repeat; the break is in that hour too.
  { days: [0, 6], start: "01:30", end: "04:15", breakStart: "02:10", breakEnd: "02:50" },
  // Nearly the whole day, every day, break at the very start.
  { days: [0, 1, 2, 3, 4, 5, 6], start: "00:00", end: "23:59", breakStart: "00:00", breakEnd: "00:45" },
  // One day a week, ending where it starts the next day but one minute.
  { days: [3], start: "13:15", end: "13:14", breakStart: "", breakEnd: "" }
];

const brokenSchedules = [
  { days: [], start: "09:00", end: "17:00", breakStart: "", breakEnd: "" },
  { days: [1, 7], start: "09:00", end: "17:00", breakStart: "", breakEnd: "" },
  { days: [-1], start: "09:00", end: "17:00", breakStart: "", breakEnd: "" },
  { days: [1], start: "09:00", end: "09:00", breakStart: "", breakEnd: "" },
  { days: [1], start: "9:00", end: "17:00", breakStart: "", breakEnd: "" },
  { days: [1], start: "09:00", end: "24:00", breakStart: "", breakEnd: "" },
  { days: [1], start: "09:00", end: "17:60", breakStart: "", breakEnd: "" },
  { days: [1], start: "09:00", end: "17:00\n", breakStart: "", breakEnd: "" },
  { days: [1], start: "09:00", end: "17:00", breakStart: "12:00", breakEnd: "" },
  { days: [1], start: "09:00", end: "17:00", breakStart: "", breakEnd: "13:00" },
  { days: [1], start: "09:00", end: "17:00", breakStart: "13:00", breakEnd: "12:00" },
  { days: [1], start: "09:00", end: "17:00", breakStart: "12:00", breakEnd: "12:00" },
  { days: [1], start: "09:00", end: "17:00", breakStart: "08:00", breakEnd: "10:00" },
  { days: [1], start: "09:00", end: "17:00", breakStart: "16:00", breakEnd: "18:00" },
  { days: [1], start: "09:00", end: "17:00", breakStart: "09:00", breakEnd: "17:00" },
  { days: [1], start: "09:00", end: "17:00", breakStart: "09:00", breakEnd: "16:59" },
  { days: [1], start: "09:00", end: "17:00", breakStart: "16:00", breakEnd: "17:00" },
  { days: [1], start: "22:00", end: "06:00", breakStart: "23:30", breakEnd: "00:30" },
  { days: [1], start: "22:00", end: "06:00", breakStart: "21:00", breakEnd: "23:00" },
  { days: [1, 1, 2], start: "23:59", end: "00:00", breakStart: "", breakEnd: "" }
];

// Moments every `step` from `from` for `days`, off the round minute so seconds count.
function spread(from, days, step) {
  const times = [];
  for (let time = Date.parse(from + "T00:00:00Z") + 12345; time < Date.parse(from + "T00:00:00Z") + days * day; time += step) times.push(time);
  return times;
}

function momentsFor({ changes, june }) {
  // Four days in June, Friday to Monday, and three days around each clock change.
  const times = june ? spread("2026-06-12", 4, 97 * minute) : [];
  for (const change of changes) {
    times.push(...spread(new Date(Date.parse(change + "T00:00:00Z") - 1.5 * day).toISOString().slice(0, 10), 3.5, 89 * minute));
  }
  // The edges: midnight and the first schedules' shift and break times, on the dot and a
  // millisecond either side. These use the zone's own clock, set by the caller.
  for (const [month, date] of [...(june || !changes.length ? [[5, 15], [5, 13]] : []), ...changes.map(change => [Number(change.slice(5, 7)) - 1, Number(change.slice(8))])]) {
    for (const [hours, minutes] of [[0, 0], [1, 30], [2, 0], [2, 10], [2, 30], [2, 50], [3, 0], [4, 15], [9, 0], [12, 0], [13, 0], [13, 15], [17, 0], [17, 30], [22, 0], [23, 59]]) {
      const time = new Date(2026, month, date, hours, minutes).getTime();
      times.push(time - 1, time, time + 1);
    }
  }
  return [...new Set(times)].sort((a, b) => a - b);
}

const shiftRow = shift => shift ? [shift.start, shift.end, shift.pause?.[0] ?? null, shift.pause?.[1] ?? null] : null;
const sample = (list, every) => list.filter((_, index) => index % every === 0);

function zoneVectors(entry) {
  process.env.TZ = entry.zone;
  const moments = momentsFor(entry);
  const some = sample(moments, 11);
  const few = sample(moments, 37);
  // Noon on a day the clocks change, so that day's scale and bar are always among the cases.
  const changeDays = entry.changes.map(change => new Date(2026, Number(change.slice(5, 7)) - 1, Number(change.slice(8)), 12).getTime());
  const out = { zone: entry.zone };

  out.dayProgress = moments.map(now => {
    const { percent, start, end } = clock.dayProgress(new Date(now));
    return [now, percent, start, end];
  });

  // [now, state, percent, end, resume, next, shift]. A shift that is the same as in the row
  // before is written "=", which most are.
  out.workdayProgress = schedules.map(schedule => {
    let last = "";
    return moments.map(now => {
      const result = clock.workdayProgress(new Date(now), schedule);
      const shift = shiftRow(result.shift);
      const same = shift !== null && JSON.stringify(shift) === last;
      last = JSON.stringify(shift);
      return [now, result.state, result.percent ?? null, result.end ?? null, result.resume ?? null, result.next ?? null, same ? "=" : shift];
    });
  });

  out.scheduledShifts = schedules.map(schedule => few.map(now =>
    [now, clock.scheduledShifts(new Date(now), schedule).map(shiftRow)]));

  // The day's bar, the shift's bar with its break, and a range part-way between the two,
  // as drawn while the timeline zooms.
  out.timelineBlocks = [];
  for (const now of [...sample(moments, 113), ...changeDays.slice(0, 1)]) {
    const date = new Date(now);
    const dayRange = clock.dayProgress(date);
    const add = (from, to, pause) => out.timelineBlocks.push([now, from, to, pause ?? null,
      clock.timelineBlocksFor(date, from, to, pause).map(block => [block.start, block.end, block.lit, block.current, block.paused, block.color])]);
    add(dayRange.start, dayRange.end, null);
    for (const schedule of schedules.slice(1, 4)) {
      const { shift } = clock.workdayProgress(date, schedule);
      if (!shift) continue;
      add(shift.start, shift.end, shift.pause);
      add(dayRange.start + (shift.start - dayRange.start) * 0.3721, dayRange.end + (shift.end - dayRange.end) * 0.3721, shift.pause);
    }
  }

  out.scaleMarks = [];
  for (const now of [...few, ...changeDays]) {
    const date = new Date(now);
    const dayRange = clock.dayProgress(date);
    const ranges = [[dayRange.start, dayRange.end], [now, now + 5 * hour + 1234.5], [now - 0.25, now + 90 * minute]];
    for (const schedule of schedules.slice(1, 4)) {
      const { shift } = clock.workdayProgress(date, schedule);
      if (shift) ranges.push([shift.start, shift.end]);
    }
    for (const [from, to] of ranges) {
      // Ten-minute marks only where the extension draws them: on ranges shorter than a day.
      for (const step of to - from > 12 * hour ? [30, 60] : [10, 30, 60]) {
        out.scaleMarks.push([from, to, step, clock.scaleMarks(from, to, step).map(mark => [mark.time, mark.hour, mark.minute])]);
      }
    }
  }

  const alarmSets = [["07:30"], ["00:00", "23:59", "12:00"], ["02:30", "01:30", "bad", "25:00", "02:30"], []];
  out.alarmsBetween = [];
  for (const now of few) {
    const dayRange = clock.dayProgress(new Date(now));
    for (const times of alarmSets) {
      for (const [from, to] of [[dayRange.start, dayRange.end], [now, now + 9 * hour], [now + 0.5, now + 3 * day - 0.5]]) {
        out.alarmsBetween.push([times, from, to, clock.alarmsBetween(times, from, to)]);
      }
    }
  }

  out.nextAlarmTime = [];
  for (const now of [...some, ...changeDays.flatMap(noon => [noon - 12 * hour, noon - 11 * hour, noon - 10 * hour + 1])]) {
    for (const time of ["00:00", "02:30", "01:30", "09:00", "23:59"]) out.nextAlarmTime.push([time, now, nextAlarmTime(time, new Date(now))]);
  }

  // [now, mode, schedule (index, or -1 for none), autoDay, reason, percent]
  out.progressPercent = [];
  for (const now of some) {
    for (const [mode, schedule, autoDay] of [["day", 0, false], ["workday", 0, false], ["workday", 0, true], ["workday", 1, false],
      ["workday", 2, true], ["workday", 3, true], ["workday", 4, false], ["day", 2, true], ["workday", -1, true], ["workday", -1, false]]) {
      const value = schedule < 0 ? null : schedules[schedule];
      out.progressPercent.push([now, mode, schedule, autoDay,
        clock.autoDayReason(new Date(now), mode, value, autoDay), clock.progressPercent(new Date(now), mode, value, autoDay)]);
    }
  }

  // clock.mjs formats in the browser's language; the port writes times the en-US way.
  out.formatTime = [];
  for (const now of few) {
    for (const [hour12, seconds] of [[true, false], [false, false], [true, true], [false, true]]) {
      out.formatTime.push([now, hour12, seconds, new Intl.DateTimeFormat("en-US", {
        hour: "numeric", minute: "2-digit", second: seconds ? "2-digit" : undefined, hourCycle: hour12 ? "h12" : "h23"
      }).format(now).replace(/\s/g, " ")]);
    }
  }
  return out;
}

const durations = [-5, 0, 1, 59999, 60000, 60001, 59 * minute, hour, hour + 1, 90 * minute, 24 * hour, 24 * hour + 1,
  25 * hour, 49 * hour + 5 * minute, 7 * day, 3 * day + 4 * hour, 1234567.89, 86399999, 86400001];
const positions = [-1, 0, 0.001, 0.1, 0.2499, 0.25, 0.3333, 0.49, 0.4999999, 0.5, 0.5000001, 0.6, 0.75, 0.9, 0.999, 1, 2,
  ...Array.from({ length: 48 }, (_, index) => (index + 0.5) / 48)];

console.log(JSON.stringify({
  source: "clock.mjs and alarms.mjs of the Progressive Day extension, as copied beside this file",
  schedules,
  scheduleError: [...schedules, clock.suggestedSchedule, ...brokenSchedules].map(schedule => [schedule, clock.scheduleError(schedule)]),
  duration: durations.map(value => [value, clock.duration(value)]),
  progressColor: positions.flatMap(position => [true, false].map(dark => [position, dark, clock.progressColor(position, dark)])),
  zones: zones.map(zoneVectors)
}));
