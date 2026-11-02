const m = db.getSiblingDB("mobility");

printjson(
  m.journey_search.updateMany(
    {
      _id: /^LAB05:/,
      "departures.tripId": "LAB05-T-OK",
    },
    {
      $set: {
        "departures.$[trip].status": "Cancelled",
      },
    },
    {
      arrayFilters: [
        {
          "trip.tripId": "LAB05-T-OK",
        },
      ],
    },
  ),
);

// Cancel LAB05-T-OK only in document A.
/*
printjson(
    m.journey_search.updateOne(
        { _id: "LAB05:A" },
        {
            $set: {
                "departures.$[trip].status": "Cancelled"
            }
        },
        {
            arrayFilters: [
                { "trip.tripId": "LAB05-T-OK" }
            ]
        }
    )
);
 /

// Repair inconsistent data by cancelling the same trip in all documents.
/
printjson(
    m.journey_search.updateOne(
        { _id: "LAB05:C" },
        {
            $set: {
                "departures.$[trip].status": "Cancelled"
            }
        },
        {
            arrayFilters: [
                { "trip.tripId": "LAB05-T-OK" }
            ]
        }
    )
);
/

// Move every copy of LAB05-T-OK to: departure: 07:05 & arrival: 07:25
/
printjson(
    m.journey_search.updateMany(
        {
            _id: /^LAB05:/,
            "departures.tripId": "LAB05-T-OK"
        },
        {
            $set: {
                "departures.$[trip].departureUtc":
                    ISODate("2026-10-02T07:05:00Z"),

                "departures.$[trip].arrivalUtc":
                    ISODate("2026-10-02T07:25:00Z")
            }
        },
        {
            arrayFilters: [
                { "trip.tripId": "LAB05-T-OK" }
            ]
        }
    )
);
/

// Change the price from 36.00 DKK to 40.00 DKK for documents belonging to: cityId = CPH & routeId = LINE-M2
/
printjson(
    m.journey_search.updateMany(
        {
            _id: /^LAB05:/,
            cityId: "CPH",
            routeId: "LINE-M2"
        },
        {
            $set: {
                price: NumberDecimal("40.00")
            }
        }
    )
);
/


/
matchedCount counts documents containing LAB05-T-OK, regardless of its current status.
modifiedCount counts documents whose values actually changed.

The second execution doesn't change anything because the trip is already cancelled. This demonstrates an idempotent update.
 */
