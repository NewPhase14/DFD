const collection = db.getSiblingDB("mobility").journey_search;
const start = new Date("2026-10-02T06:00:00Z");
const end = new Date("2026-10-02T07:00:00Z");

const wrong = collection.find({
  _id: /^LAB05:/,
  cityId: "CPH",
  fromStopId: "STOP-NORREPORT",
  toStopId: "STOP-AIRPORT",
  departures: {
    $elemMatch: {
      status: "Scheduled",
      departureUtc: {$gte: start, $lt: end}
    }
  }
}).toArray();

printjson(wrong.map(function (document) {
  return document._id;
}));

const documentB = collection.findOne({_id: "LAB05:B"});
printjson(documentB.departures.map(function (departure) {
  return {
    tripId: departure.tripId,
    status: departure.status,
    departureUtc: departure.departureUtc
  };
}));
