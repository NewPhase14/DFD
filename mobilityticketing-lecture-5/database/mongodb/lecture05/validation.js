const m = db.getSiblingDB("mobility");
const invalid = m.journey_search.findOne({ _id: "LAB05:A" });

invalid._id = "LAB05:INVALID";

// Change one field so the document becomes invalid.

//invalid.departures[0].departureUtc = "INVALID-STRING";

invalid.departures[0].availableSeats = -1;

// Then try m.journey_search.insertOne(invalid).
try {
    m.journey_search.insertOne(invalid);
} catch (error) {
    if (error.code === 121) {
        print("Validation error caught: code 121");
    }
    else {
        print("validation error message: " + error.errmsg);
    }
}



