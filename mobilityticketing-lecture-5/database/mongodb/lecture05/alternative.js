const database = db.getSiblingDB("mobility");
const embedded = database.journey_search;
const trips = database.journey_search_by_trip;
const fixture = {_id: /^LAB05:/};

const documents = embedded.find({
  _id: /^LAB05:[A-F]$/
}).toArray().flatMap(function (journey) {
  return journey.departures.map(function (departure) {
    return {
      _id: "LAB05:" + JSON.stringify([
        journey.cityId,
        journey.routeId,
        journey.fromStopId,
        journey.toStopId,
        departure.tripId
      ]),
      cityId: journey.cityId,
      routeId: journey.routeId,
      fromStopId: journey.fromStopId,
      toStopId: journey.toStopId,
      tripId: departure.tripId,
      departureUtc: departure.departureUtc,
      arrivalUtc: departure.arrivalUtc,
      status: departure.status,
      availableSeats: departure.availableSeats,
      price: journey.price,
      currency: journey.currency,
      schemaVersion: NumberInt(1)
    };
  });
});

trips.deleteMany(fixture);
trips.insertMany(documents);

print("Alternative document count: " + trips.countDocuments(fixture));

function validateInput(query) {
  const ids = ["cityId", "fromStopId", "toStopId"];

  if (!query || ids.some(function (key) {
    return typeof query[key] !== "string" || query[key].trim() === "";
  })) {
    throw new Error("Invalid search input");
  }

  if (!(query.start instanceof Date) || !(query.end instanceof Date) ||
      !Number.isFinite(query.start.getTime()) ||
      !Number.isFinite(query.end.getTime()) ||
      query.end <= query.start) {
    throw new Error("Invalid search input");
  }
}

const input = {
  cityId: "CPH",
  fromStopId: "STOP-NORREPORT",
  toStopId: "STOP-AIRPORT",
  start: new Date("2026-10-02T06:00:00Z"),
  end: new Date("2026-10-02T07:00:00Z")
};

function searchTrips(query) {
  validateInput(query);

  return trips.find({
    _id: /^LAB05:/,
    cityId: query.cityId,
    fromStopId: query.fromStopId,
    toStopId: query.toStopId,
    status: "Scheduled",
    departureUtc: {$gte: query.start, $lt: query.end}
  }, {
    _id: 0,
    cityId: 1,
    routeId: 1,
    fromStopId: 1,
    toStopId: 1,
    tripId: 1,
    departureUtc: 1,
    arrivalUtc: 1,
    availableSeats: 1,
    price: 1,
    currency: 1
  }).sort({departureUtc: 1}).toArray();
}

const cases = [
  ["Normal search", input],
  ["End at 06:20", {...input, end: new Date("2026-10-02T06:20:00Z")}],
  ["Start at 06:20", {...input, start: new Date("2026-10-02T06:20:00Z")}],
  ["Reverse direction", {
    ...input,
    fromStopId: "STOP-AIRPORT",
    toStopId: "STOP-NORREPORT"
  }],
  ["3 October", {
    ...input,
    start: new Date("2026-10-03T06:00:00Z"),
    end: new Date("2026-10-03T07:00:00Z")
  }],
  ["No matching destination", {...input, toStopId: "STOP-NO-MATCH"}]
];

cases.forEach(function (test) {
  print(test[0]);
  printjson(searchTrips(test[1]));
});

/*
trips.updateMany(
    {_id: /^LAB05:/, tripId: "LAB05-T-OK"},
    {$set: {status: "Cancelled"}}
);

cases.forEach(function (test) {
  print(test[0]);
  printjson(searchTrips(test[1]));
});
 */

/* Compare the two models 
The original model stores multiple departures in one document, while the alternative model stores each departure separately.

The alternative model makes searching and updating easier because it does not require $unwind or arrayFilters.

Both models duplicate some trip data, so changes must still be applied to every relevant copy.

I would continue with the alternative model, because it has simpler queries and updates, and avoids documents growing indefinitely as more departures are added.
*/