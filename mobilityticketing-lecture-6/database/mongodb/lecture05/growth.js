const m = db.getSiblingDB("mobility");

const original = m.journey_search.findOne({
  _id: "LAB05:A",
});

const growth = {
  ...original,
  id: "LAB05:GROWTH",
};

growth.departures = Array.from({ length: 100 }, (_, i) => ({
  ...original.departures[0],
  tripId: `LAB05-GROWTH-${i}`,
}));

m.journey_search.deleteOne({ _id: "LAB05:GROWTH" });

// TODO: insert growth into journey_search.
// Insert document with 100 departures
m.journey_search.insertOne(growth);

printjson(
    m.journey_search.aggregate([
      {
        $match: {
          _id: "LAB05:GROWTH",
        },
      },
      {
        $project: {
          _id: 0,
          bytes: {
            $bsonSize: "$$ROOT",
          },
          departures: {
            $size: "$departures",
          },
        },
      },
    ]).toArray(),
);

/*
With 100 departures, the document size was 12,307 bytes. With 1,000 departures, it increased to 123,007 bytes, approximately 10 times larger.
To prevent unlimited growth, I would split documents by date and only store departures within a limited time window, such as the next 14 days.
 */