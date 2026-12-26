for n in ${@:-deadeye rivet torch duck barrage brute burner salvo relay}; do python3 g_$n.py || exit 1; done
