const collection = db.getSiblingDB("mobility").journey_search;
const fixture = {_id: /^LAB05:/};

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

function search(query) {
    validateInput(query);

    return collection.aggregate([
        {
            $match: {
                ...fixture,
                cityId: query.cityId,
                fromStopId: query.fromStopId,
                toStopId: query.toStopId,
                departures: {
                    $elemMatch: {
                        status: "Scheduled",
                        departureUtc: {$gte: query.start, $lt: query.end}
                    }
                }
            }
        },
        {$unwind: "$departures"},
        {
            $match: {
                "departures.status": "Scheduled",
                "departures.departureUtc": {
                    $gte: query.start,
                    $lt: query.end
                }
            }
        },
        {
            $project: {
                _id: 0,
                cityId: 1,
                routeId: 1,
                fromStopId: 1,
                toStopId: 1,
                tripId: "$departures.tripId",
                departureUtc: "$departures.departureUtc",
                arrivalUtc: "$departures.arrivalUtc",
                availableSeats: "$departures.availableSeats",
                price: 1,
                currency: 1
            }
        },
        {$sort: {departureUtc: 1}}
    ]).toArray();
}

const input = {
    cityId: "CPH",
    fromStopId: "STOP-NORREPORT",
    toStopId: "STOP-AIRPORT",
    start: new Date("2026-10-02T06:00:00Z"),
    end: new Date("2026-10-02T07:00:00Z")
};

printjson(search(input));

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
    printjson(search(test[1]));
});

for (const invalid of [
    {...input, end: input.start},
    {...input, toStopId: ""}
]) {
    let rejected = false;

    try {
        search(invalid);
    } catch (error) {
        rejected = error.message === "Invalid search input";
    }

    if (!rejected) {
        throw new Error("Invalid input was accepted");
    }
}